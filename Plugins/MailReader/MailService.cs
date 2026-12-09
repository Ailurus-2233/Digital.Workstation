using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Avalonia.Threading;
using DigitalWorkstation.Core.Abstractions.Network;
using DigitalWorkstation.Core.Abstractions.Notifications;
using MailKit.Net.Proxy;
using DigitalWorkstation.Core.Abstractions.Services;
using DigitalWorkstation.Core.Abstractions.Settings;
using DigitalWorkstation.Core.Common.Events;
using DigitalWorkstation.MailReader.Resources;
using MailKit;
using MailKit.Net.Imap;
using MailKit.Net.Pop3;
using MailKit.Security;

namespace DigitalWorkstation.MailReader;

/// <summary>Owns one account and one in-flight refresh. Network/MIME work runs off the UI thread;
/// only a complete snapshot for the current generation can replace the visible inbox.</summary>
public sealed partial class MailService : ObservableObject, IModuleService
{
    private readonly ISettingsService _settings;
    private readonly INetworkService? _network;
    private readonly INotifyService? _notifications;
    private readonly ICredentialStore _credentials;
    private readonly IEventAggregator _events;
    private readonly Func<ImapClient> _createClient;
    private readonly Func<Pop3Client> _createPop3Client;
    private readonly IMailCache? _cache;
    private readonly DispatcherTimer? _pollTimer;
    private string? _cacheAccountKey;
    private bool _cacheNeedsWrite;
    private const int PageSize = 100;
    private bool _pendingAutomaticRefresh;
    private int _lifecycle;
    internal Task AutomaticRefresh { get; private set; } = Task.CompletedTask;
    private CancellationTokenSource? _request;
    private CancellationTokenSource? _loginRequest;
    private bool _applyingLogin;
    private int _generation;
    private int _refreshing;
    private volatile bool _running;
    private bool _resetting;
    private MailAccount _account;

    public MailService(ISettingsService settings, ICredentialStore credentials, IEventAggregator events, INetworkService network,
        INotifyService notifications)
        : this(settings, credentials, events, () => new ImapClient { Timeout = 30000 },
            cache: new MailCache(MailCache.DefaultDirectory), automatic: true, network: network, notifications: notifications) { }

    internal MailService(ISettingsService settings, ICredentialStore credentials, IEventAggregator events)
        : this(settings, credentials, events, () => new ImapClient { Timeout = 30000 },
            cache: new MailCache(MailCache.DefaultDirectory), automatic: true) { }

    internal MailService(ISettingsService settings, ICredentialStore credentials, IEventAggregator events,
        Func<ImapClient> createClient, Func<Pop3Client>? createPop3Client = null,
        IMailCache? cache = null, bool automatic = false, TimeSpan? pollInterval = null, INetworkService? network = null,
        INotifyService? notifications = null)
    {
        _settings = settings;
        _credentials = credentials;
        _events = events;
        _network = network;
        _notifications = notifications;
        _createClient = createClient;
        _createPop3Client = createPop3Client ?? (() => new Pop3Client { Timeout = 30000 });
        _cache = cache;
        if (automatic)
        {
            _pollTimer = new DispatcherTimer { Interval = pollInterval ?? TimeSpan.FromMinutes(5) };
            _pollTimer.Tick += (_, _) => RequestAutomaticRefresh();
        }
        _account = MailSettings.Read(settings);
    }

    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasMessages), nameof(ShowInboxWarning))]
    private IReadOnlyList<MailMessage> _messages = [];
    [ObservableProperty, NotifyPropertyChangedFor(nameof(SelectedThread))] private MailThread[] _threads = [];
    partial void OnMessagesChanged(IReadOnlyList<MailMessage> value) => Threads = MailThread.Build(value, Threads);
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasSelectedMessage), nameof(SelectedThread))] private MailMessage? _selectedMessage;
    public MailThread? SelectedThread => SelectedMessage is null ? null :
        Threads.SelectMany(MailThread.Flatten).FirstOrDefault(n => !n.IsGroup && n.Message.Id == SelectedMessage.Id);
    [ObservableProperty, NotifyPropertyChangedFor(nameof(EmptyInboxText))] private string _status = MailResources.ConfigureHint;
    public string EmptyInboxText => Status == MailResources.PasswordRequired ? MailResources.SignInHint :
        Status == MailResources.InvalidConfiguration || Status == MailResources.ConfigureHint ? MailResources.ConfigureHint :
        Status == MailResources.Empty || Status == MailResources.Loading ? Status : MailResources.NoMessagesToDisplay;
    [ObservableProperty] private string _cacheStatus = "";
    [ObservableProperty] private string _password = "";
    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private bool _hasOlderMessages;
    [ObservableProperty] private bool _mailboxOnline;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(ShowInboxWarning))] private string _inboxFeedback = MailResources.ConfigureHint;
    public bool HasMessages => Messages.Count > 0;
    public bool ShowInboxWarning => HasMessages && InboxFeedback.Length > 0;
    public bool HasSelectedMessage => SelectedMessage is not null;
    public string AccountDisplay => $"{_account.Protocol} · {_account.Username} · {_account.Server}";

    public void Start()
    {
        if (_running) return;
        _running = true;
        var lifecycle = Interlocked.Increment(ref _lifecycle);
        _events.GetEvent<SettingChangedEvent>().Subscribe(SettingsChanged);
        void SyncAccount()
        {
            if (!_running || lifecycle != _lifecycle) return;
            // Stop unsubscribes, so settings may have changed while this instance was idle.
            var account = MailSettings.Read(_settings);
            if (account != _account) ResetAccount(account);
        }
        if (Dispatcher.UIThread.CheckAccess()) SyncAccount(); else Dispatcher.UIThread.Post(SyncAccount);
        Dispatcher.UIThread.Post(() =>
        {
            if (!_running || lifecycle != _lifecycle) return;
            _pollTimer?.Start();
            _pendingAutomaticRefresh = _refreshing != 0;
            RequestAutomaticRefresh();
        });
    }
    private void RequestAutomaticRefresh()
    {
        if (!_running || _pollTimer is null) return;
        if (_refreshing != 0) return;
        if (string.IsNullOrWhiteSpace(_account.Server) && string.IsNullOrWhiteSpace(_account.Username))
        {
            InboxFeedback = Status = MailResources.ConfigureHint;
            return;
        }
        AutomaticRefresh = RefreshAsync();
    }
    public void Stop()
    {
        _running = false;
        _loginRequest?.Cancel();
        var lifecycle = Interlocked.Increment(ref _lifecycle);
        _events.GetEvent<SettingChangedEvent>().Unsubscribe(SettingsChanged);
        Interlocked.Increment(ref _generation);
        _request?.Cancel();
        void End()
        {
            if (lifecycle != _lifecycle) return;
            _pollTimer?.Stop();
            _pendingAutomaticRefresh = false;
            _cacheAccountKey = null;
            HasOlderMessages = false;
            MailboxOnline = false;
            Password = ""; Messages = []; SelectedMessage = null; CacheStatus = "";
            InboxFeedback = "";
            _events.GetEvent<CloseMainDocumentsEvent>().Publish(MailMainView.ViewId);
        }
        if (Dispatcher.UIThread.CheckAccess()) End(); else Dispatcher.UIThread.Post(End);
    }
    private void SettingsChanged(SettingChanged changed)
    {
        if (!changed.SettingId.StartsWith("mail-reader.", StringComparison.Ordinal)) return;
        Interlocked.Increment(ref _generation);
        _request?.Cancel();
        void Reset()
        {
            ResetAccount(MailSettings.Read(_settings));
            if (_pollTimer is not null && _running && !_applyingLogin)
            {
                _pendingAutomaticRefresh = _refreshing != 0;
                RequestAutomaticRefresh();
            }
        }
        if (Dispatcher.UIThread.CheckAccess()) Reset(); else Dispatcher.UIThread.Post(Reset);
    }
    private void ResetAccount(MailAccount account)
    {
        if (account.Key != _account.Key)
            _events.GetEvent<CloseMainDocumentsEvent>().Publish(MailMainView.ViewId);
        _account = account;
        _resetting = true;
        Password = "";
        _resetting = false;
        Messages = [];
        SelectedMessage = null;
        _cacheAccountKey = null;
        HasOlderMessages = false;
        MailboxOnline = false;
        CacheStatus = "";
        InboxFeedback = Status = MailResources.ConfigureHint;
        OnPropertyChanged(nameof(AccountDisplay));
    }
    partial void OnPasswordChanged(string value)
    {
        if (_resetting) return;
        MailboxOnline = false;
        if (IsBusy) Status = MailResources.Cancelled;
        Interlocked.Increment(ref _generation);
        _request?.Cancel();
    }
    [RelayCommand]
    private void OpenMessage(MailMessage message)
    {
        SelectedMessage = message;
        _events.GetEvent<OpenMainDocumentEvent>().Publish(new MainDocument(
            MailMainView.ViewId, message.Id, message.Subject, message));
    }
    internal async Task<string> AuthenticateAsync(ISettingGroupDraft draft, MailAccount account, string loginCode,
        bool rememberCode, CancellationToken token)
    {
        if (token.IsCancellationRequested || account != MailSettings.Read(draft)) return MailResources.LoginCancelled;
        if (!_running || _loginRequest is not null) return Report(NotifyLevel.Warning, MailResources.LoginUnavailable);
        string Report(NotifyLevel level, string outcome)
        {
            _notifications?.Notify(level, outcome);
            return outcome;
        }
        if (!account.IsValid) return Report(NotifyLevel.Warning, MailResources.InvalidConfiguration);
        if (string.IsNullOrEmpty(loginCode)) return Report(NotifyLevel.Warning, MailResources.PasswordRequired);
        using var request = CancellationTokenSource.CreateLinkedTokenSource(token);
        _loginRequest = request;
        var generation = _generation;
        try
        {
            await Task.Run(async () =>
            {
                using IMailService client = account.Protocol == MailProtocol.POP3 ? _createPop3Client() : _createClient();
                await LoginAsync(client, account, loginCode, request.Token);
                await client.DisconnectAsync(true, request.Token);
            }, request.Token);
            if (request.IsCancellationRequested || generation != _generation || account != MailSettings.Read(draft))
                return MailResources.LoginCancelled;

            // Saving the group publishes settings changes synchronously. Start its inbox refresh
            // once the verified session credential is available for the new account.
            _applyingLogin = true;
            try
            {
                if (!draft.TrySave()) return Report(NotifyLevel.Warning, MailResources.LoginSettingsSaveFailed);
                if (!_running || _account != account || request.IsCancellationRequested) return MailResources.LoginCancelled;
                Password = loginCode;
            }
            finally { _applyingLogin = false; }

            _notifications?.Notify(NotifyLevel.Success, MailResources.MailAuthenticated);
            if (_pollTimer is not null)
            {
                _pendingAutomaticRefresh = _refreshing != 0;
                RequestAutomaticRefresh();
            }
            if (!rememberCode) return MailResources.LoginSucceeded;
            // The account has committed. Leaving the editor can suppress its feedback,
            // but must allow this account's credential write to finish.
            bool saved;
            try { saved = await _credentials.SaveAsync(account.Key, loginCode, CancellationToken.None); }
            catch { saved = false; }
            if (!_running || account != _account) return MailResources.LoginCancelled;
            if (!saved) _notifications?.Notify(NotifyLevel.Warning, MailResources.SessionOnly);
            return saved ? MailResources.LoginSucceeded : $"{MailResources.LoginSucceeded} {MailResources.SessionOnly}";
        }
        catch (OperationCanceledException) { return MailResources.LoginCancelled; }
        catch (Exception failure)
        {
            if (request.IsCancellationRequested || !_running || generation != _generation || account != MailSettings.Read(draft))
                return MailResources.LoginCancelled;
            return Report(NotifyLevel.Error, failure switch
            {
                MailKit.Security.AuthenticationException => MailResources.AuthenticationFailed,
                SslHandshakeException => MailResources.TlsFailed,
                NetworkProxyException => MailResources.ProxyFailed,
                _ => MailResources.LoginConnectionFailed
            });
        }
        finally { _loginRequest = null; }
    }

    internal void ReportLinkFailure() => _notifications?.Notify(NotifyLevel.Error, MailResources.LinkFailed);

    [RelayCommand]
    private Task RefreshAsync() => SyncInboxAsync(false);

    [RelayCommand]
    private Task LoadOlderAsync() => HasOlderMessages ? SyncInboxAsync(true) : Task.CompletedTask;

    private async Task SyncInboxAsync(bool older)
    {
        if (!_running || Interlocked.Exchange(ref _refreshing, 1) != 0) return;
        using var request = new CancellationTokenSource();
        _request = request;
        var generation = _generation;
        var account = _account;
        var password = Password;
        var notice = "";
        var cacheWarning = "";
        (NotifyLevel Level, string Text)? notification = null;
        IsBusy = true;
        InboxFeedback = "";
        try
        {
            if (!account.IsValid)
            {
                notice = Status = account.Server.Length == 0 && account.Username.Length == 0
                    ? MailResources.ConfigureHint : MailResources.InvalidConfiguration;
                notification = (NotifyLevel.Warning, string.Format(MailResources.MailLoadFailed, notice));
                return;
            }
            if (_cache is not null && _cacheAccountKey != account.Key)
            {
                try
                {
                    var cached = await Task.Run(() => _cache.ReadAsync(account.Key, request.Token), request.Token);
                    if (generation != _generation || !_running) return;
                    _cacheAccountKey = account.Key;
                    _cacheNeedsWrite = cached.Count == 0;
                    Messages = cached;
                    CacheStatus = cached.Count == 0 ? "" : string.Format(MailResources.CacheLoaded, cached.Count);
                }
                catch (OperationCanceledException) { throw; }
                catch { if (generation == _generation && _running) { _cacheNeedsWrite = true; cacheWarning = CacheStatus = MailResources.CacheReadFailed; } }
                if (generation != _generation || !_running) return;
            }
            Status = MailResources.Loading;
            if (string.IsNullOrEmpty(password))
            {
                var result = await _credentials.ReadAsync(account.Key, request.Token);
                if (generation != _generation || !_running) return;
                password = result.Password ?? "";
                if (password.Length == 0)
                {
                    Status = MailResources.PasswordRequired;
                    notice = result.SecureStorageAvailable ? MailResources.SignInHint : $"{MailResources.SignInHint} {MailResources.SessionOnly}";
                    notification = (NotifyLevel.Warning, string.Format(MailResources.MailLoadFailed, notice));
                    return;
                }
            }
            var previous = Messages;
            var inboxResult = await Task.Run(() => FetchAsync(account, password, previous, older, request.Token), request.Token);
            if (generation != _generation || !_running) return;
            _cacheAccountKey = account.Key;
            var messages = inboxResult.Messages;
            HasOlderMessages = inboxResult.HasOlder;
            if (!messages.SequenceEqual(previous, ReferenceEqualityComparer.Instance))
            {
                var previousId = SelectedMessage?.Id;
                Messages = messages;
                SelectedMessage = messages.FirstOrDefault(message => message.Id == previousId);
                _cacheNeedsWrite = true;
            }
            MailboxOnline = true;
            Status = messages.Count == 0 ? MailResources.Empty : string.Format(MailResources.Loaded, messages.Count);
            if (messages.Count == 0) notice = Status;
            if (_cache is not null)
            {
                try
                {
                    if (_cacheNeedsWrite)
                        await Task.Run(() => _cache.WriteAsync(account.Key, messages, request.Token), request.Token);
                    if (generation == _generation && _running) { _cacheNeedsWrite = false; CacheStatus = MailResources.CacheSaved; }
                }
                catch (OperationCanceledException) { throw; }
                catch { if (generation == _generation && _running) cacheWarning = CacheStatus = MailResources.CacheWriteFailed; }
            }
            var completed = string.Format(MailResources.MailLoadCompleted, messages.Count);
            notification = cacheWarning.Length == 0 ? (NotifyLevel.Success, completed) : (NotifyLevel.Warning, $"{completed} {cacheWarning}");
        }
        catch (Exception failure)
        {
            if (_running && generation == _generation)
            {
                MailboxOnline = false;
                notice = Status = failure switch
                {
                    OperationCanceledException => MailResources.Cancelled,
                    MailKit.Security.AuthenticationException => MailResources.AuthenticationFailed,
                    SslHandshakeException => MailResources.TlsFailed,
                    NetworkProxyException => MailResources.ProxyFailed,
                    Pop3IdentityException => MailResources.Pop3IdentityFailed,
                    _ => MailResources.ConnectionFailed
                };
                if (failure is not OperationCanceledException)
                    notification = (NotifyLevel.Error, string.Format(MailResources.MailLoadFailed, notice));
            }
        }
        finally
        {
            _request = null;
            if (_running && generation == _generation)
                InboxFeedback = string.Join(Environment.NewLine, new[] { notice, cacheWarning }.Where(text => text.Length > 0));
            IsBusy = false;
            Interlocked.Exchange(ref _refreshing, 0);
            if (_running && _pendingAutomaticRefresh)
            {
                _pendingAutomaticRefresh = false;
                Dispatcher.UIThread.Post(RequestAutomaticRefresh);
            }
            if (_running && generation == _generation && !request.IsCancellationRequested && notification is {} result)
                _notifications?.Notify(result.Level, result.Text);
        }
    }

    private sealed record InboxResult(IReadOnlyList<MailMessage> Messages, bool HasOlder);

    private async Task<InboxResult> FetchAsync(MailAccount account, string password, IReadOnlyList<MailMessage> previous,
        bool older, CancellationToken token)
    {
        var known = previous.ToDictionary(m => m.Id, StringComparer.Ordinal);
        if (account.Protocol == MailProtocol.POP3) return await FetchPop3Async(account, password, known, older, token);
        using var client = _createClient();
        // Default certificate validation remains enabled; StartTls is mandatory, never opportunistic.
        await LoginAsync(client, account, password, token);
        var inbox = client.Inbox;
        await inbox.OpenAsync(FolderAccess.ReadOnly, token);
        int count = inbox.Count;
        string prefix = $"{account.Key}:{inbox.UidValidity}:";
        var previousUids = known.Keys.Where(k => k.StartsWith(prefix, StringComparison.Ordinal))
            .Select(k => uint.TryParse(k.AsSpan(prefix.Length), out var uid) ? uid : 0).Where(uid => uid != 0).ToArray();
        // Look back one extra page of lightweight IDs. If a burst of arrivals displaced
        // the oldest loaded UID, reconcile the full UID index without fetching old bodies.
        int offset = Math.Max(0, count - (previousUids.Length == 0 ? PageSize :
            previousUids.Length + PageSize + (older ? PageSize : 0)));
        async Task<UniqueId[]> ReadIds(int start, int end)
        {
            if (start > end) return [];
            var summaries = await inbox.FetchAsync(start, end, MessageSummaryItems.UniqueId, token);
            var ids = summaries.Where(s => s.Index >= start && s.Index <= end && s.UniqueId.IsValid)
                .OrderBy(s => s.Index).Select(s => s.UniqueId).ToArray();
            if (ids.Length != end - start + 1) throw new IOException("Mailbox changed during UID reconciliation.");
            return ids;
        }
        var uids = await ReadIds(offset, count - 1);
        uint oldestKnown = previousUids.Length > 0 ? previousUids.Min() : 0;
        if (offset > 0 && oldestKnown != 0 &&
            (uids[0].Id > oldestKnown || older && uids[Math.Min(PageSize - 1, uids.Length - 1)].Id >= oldestKnown))
        {
            uids = [..await ReadIds(0, offset - 1), ..uids];
            offset = 0;
        }
        string IdAt(int i) => prefix + uids[i].Id;
        int first = WindowStart(uids.Length, IdAt, known, older && previousUids.Length > 0);
        var missing = Enumerable.Range(first, uids.Length-first).Where(i=>!Reusable(known,IdAt(i)))
            .Select(i => offset+i).ToArray();
        var summaries = missing.Length == 0 ? [] : await inbox.FetchAsync(missing, MessageSummaryItems.UniqueId |
            MessageSummaryItems.Envelope | MessageSummaryItems.BodyStructure | MessageSummaryItems.References, token);
        var structures = summaries.Where(s=>s.Body != null && s.Envelope != null).ToDictionary(s=>s.UniqueId);
        async Task<MailMessage> Read(int i)
        {
            if (structures.TryGetValue(uids[i], out var summary))
            {
                // An older reference-only cache may lack sizes. Its body is still valid for this UID.
                if (known.TryGetValue(IdAt(i), out var cached) && !cached.NeedsTableRefresh && cached.ReferenceChain != null && cached.Content is {} content)
                {
                    var parts = summary.BodyParts.ToDictionary(p => p.PartSpecifier);
                    if (content.Attachments.All(a => a.Section != null && parts.ContainsKey(a.Section)))
                        return cached with { Content = new(content.Blocks, content.Images,
                            content.Attachments.Select(a => WithImapSize(a, parts[a.Section!])).ToArray()) };
                }
                return await ImapContentAsync(inbox,IdAt(i),summary,token);
            }
            // Some servers omit BODYSTRUCTURE. Even then retain only references after parsing.
            using var mime = await inbox.GetMessageAsync(uids[i],token);
            return MailContentReader.Read(IdAt(i),mime,referencesOnly:true);
        }
        var result = await ReadWindowAsync(offset, uids.Length, IdAt, Read, known, first, token);
        await client.DisconnectAsync(true, token);
        return result;
    }

    private async Task LoginAsync(IMailService client, MailAccount account, string password, CancellationToken token)
    {
        await ConnectAsync(client, account, token);
        await client.AuthenticateAsync(account.Username, password, token);
    }

    private async Task ConnectAsync(IMailService client, MailAccount account, CancellationToken token)
    {
        var port = int.Parse(account.Port);
        var tls = account.Tls == MailTls.SslOnConnect ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls;
        var route = _network is null ? null : await _network.GetProxyAsync(MailPlugin.Id, token);
        if (route is null)
        {
            await client.ConnectAsync(account.Server, port, tls, token);
            return;
        }

        var host = route.Address.IdnHost;
        var proxyPort = route.Address.Port;
        IProxyClient proxy = (route.Address.Scheme, route.Credential) switch
        {
            ("http", null) => new HttpProxyClient(host, proxyPort),
            ("http", { } credential) => new HttpProxyClient(host, proxyPort, credential),
            ("socks5", null) => new Socks5Client(host, proxyPort),
            ("socks5", { } credential) => new Socks5Client(host, proxyPort, credential),
            _ => throw new NetworkProxyException()
        };
        Stream tunnel;
        try { tunnel = await proxy.ConnectAsync(account.Server, port, client.Timeout, token); }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { throw; }
        catch (Exception) { throw new NetworkProxyException(); }

        // MailKit owns the stream after connecting and validates TLS against the mailbox host.
        try { await client.ConnectAsync(tunnel, account.Server, port, tls, token); }
        catch { tunnel.Dispose(); throw; }
    }

    private sealed class Pop3IdentityException : Exception { }

    private async Task<InboxResult> FetchPop3Async(MailAccount account, string password, Dictionary<string, MailMessage> known,
        bool older, CancellationToken token)
    {
        using var client = _createPop3Client();
        await LoginAsync(client, account, password, token);
        var uids = await PopUidsAsync(client,token);
        var prefix = account.Key + ":";
        string IdAt(int i) => prefix + uids[i];
        async Task<MailMessage> Read(int i)
        {
            using var mime = await client.GetMessageAsync(i,token);
            return MailContentReader.Read(IdAt(i),mime,referencesOnly:true);
        }
        var result = await ReadWindowAsync(0, uids.Count, IdAt, Read, known, WindowStart(uids.Count,IdAt,known,older),token);
        await client.DisconnectAsync(true, token);
        return result;
    }

    private static async Task<IList<string>> PopUidsAsync(Pop3Client client,CancellationToken token)
    {
        IList<string> uids;
        try { uids = await client.GetMessageUidsAsync(token); }
        catch (Exception error) when (error is NotSupportedException or Pop3CommandException or Pop3ProtocolException)
        { throw new Pop3IdentityException(); }
        if (uids.Count != client.Count || uids.Any(string.IsNullOrWhiteSpace)
            || uids.Distinct(StringComparer.Ordinal).Count() != uids.Count)
            throw new Pop3IdentityException();

        return uids;
    }

    private static int WindowStart(int count, Func<int,string> idAt, Dictionary<string,MailMessage> known, bool older)
    {
        int start = Math.Max(0, count - PageSize);
        // Never slide already loaded history out of view when new messages arrive.
        for (int i = 0; i < start; i++)
            if (known.ContainsKey(idAt(i))) { start = i; break; }
        if (older) start = Math.Max(0, start - PageSize);
        return start;
    }
    private static bool Reusable(Dictionary<string,MailMessage> known,string id) =>
        known.TryGetValue(id,out var m) && !m.NeedsTableRefresh && m.ReferenceChain != null && m.Content is {} c &&
        c.Attachments.All(a => a.Section != null && (a.Size.HasValue || a.TransferSize.HasValue));

    private static async Task<InboxResult> ReadWindowAsync(int offset, int count, Func<int,string> idAt,
        Func<int,Task<MailMessage>> download, Dictionary<string,MailMessage> known, int start, CancellationToken token)
    {
        var messages = new List<MailMessage>(count - start);
        for (int i = start; i < count; i++)
        {
            token.ThrowIfCancellationRequested();
            var id = idAt(i);
            messages.Add(Reusable(known,id) ? known[id] : await download(i));
        }
        return new(messages.OrderByDescending(m => m.Date).ToArray(), offset + start > 0);
    }
}
