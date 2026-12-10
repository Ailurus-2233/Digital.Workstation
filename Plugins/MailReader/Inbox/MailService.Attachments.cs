using DigitalWorkstation.MailReader.Accounts;
using DigitalWorkstation.MailReader.Attachments;
using DigitalWorkstation.MailReader.Reading;
using DigitalWorkstation.MailReader.Resources;
using DigitalWorkstation.Core.Abstractions.Notifications;
using MailKit;
using MailKit.Net.Imap;
using MimeKit;

namespace DigitalWorkstation.MailReader.Inbox;

public sealed partial class MailService
{
    private static MailAttachment WithImapSize(MailAttachment file, BodyPartBasic part) =>
        file with { CachedSize = file.Size ?? (part.ContentDisposition?.Size is >= 0 ? part.ContentDisposition.Size : null),
            TransferSize = part.Octets };

    private static async Task<MailMessage> ImapContentAsync(IMailFolder folder, string id,
        IMessageSummary summary, CancellationToken token)
    {
        var body = summary.HtmlBody ?? summary.TextBody;
        using var mime = new MimeMessage();
        if (body != null)
            mime.Body = await folder.GetBodyPartAsync(summary.UniqueId, body, token);
        var parsed = MailContentReader.Read(id, mime, referencesOnly:true);
        var content = parsed.Content!;
        var embedded = content.Blocks.Where(b => b.ImageId != null).Select(b => b.ImageId).ToHashSet(StringComparer.Ordinal);
        var images = new List<MailImage>();
        var files = new List<MailAttachment>();
        foreach (var part in summary.BodyParts)
        {
            var cid = part.ContentId?.Trim('<','>');
            if (part.IsAttachment || part.FileName != null || part is BodyPartMessage)
            {
                var name = MailContentReader.SafeFileName(part.FileName ?? (part is BodyPartMessage ? "message.eml" : null));
                files.Add(WithImapSize(new(name,part.ContentType.MimeType,null)
                    { Section=part.PartSpecifier, ContentId=cid }, part));
            }
            if (cid != null && embedded.Contains(cid) && part.ContentType.MediaType.Equals("image",StringComparison.OrdinalIgnoreCase))
            {
                using var entity = await folder.GetBodyPartAsync(summary.UniqueId,part,token);
                images.Add(new(cid,part.ContentType.MimeType,MailContentReader.Decode(entity)));
            }
        }
        var e = summary.Envelope!;
        var refs = string.Join('\n',summary.References ?? []);
        return parsed with { Subject=string.IsNullOrWhiteSpace(e.Subject) ? MailResources.NoSubject : e.Subject,
            From=e.From.ToString(), To=e.To.ToString(), Cc=e.Cc.ToString(), Date=summary.Date, MessageId=e.MessageId,
            InReplyTo=e.InReplyTo, HasReplyHeader=!string.IsNullOrEmpty(e.InReplyTo) || refs.Length>0, ReferenceChain=refs,
            Content=new(content.Blocks,images.ToArray(),files.ToArray()) };
    }

    internal bool CanFetchAttachments(MailMessage message) => _running && MailboxOnline &&
        message.Id.StartsWith(_account.Key + ":",StringComparison.Ordinal) && Messages.Any(m => m.Id == message.Id);

    internal async Task SaveAttachmentsAsync(MailMessage message, MailAttachment[] files, bool zip,
        Func<Task<string?>> pick)
    {
        try
        {
            var path = await pick();
            if (path == null)
            {
                _notifications?.Notify(NotifyLevel.Information, MailResources.SaveCancelled);
                return;
            }
            var missing = files.Where(f => f.Data == null).ToArray();
            if (missing.Length > 0)
            {
                var downloaded = (await FetchAttachmentsAsync(message, missing, default)).ToDictionary(a => a.Section!);
                files = files.Select(a => a.Data != null ? a : downloaded[a.Section!]).ToArray();
            }
            Task<string?> Destination() => Task.FromResult<string?>(path);
            if (zip) await MailAttachmentSaver.SaveImagesAsync(files, Destination);
            else await MailAttachmentSaver.SaveAsync(files.Single(), Destination);
        }
        catch
        {
            _notifications?.Notify(NotifyLevel.Error, MailResources.AttachmentSaveFailed);
            return;
        }
        _notifications?.Notify(NotifyLevel.Success, MailResources.AttachmentSaved);
    }

    // Authenticate using the current account, never a URL or credentials supplied by the message.
    internal async Task<MailAttachment[]> FetchAttachmentsAsync(MailMessage message, MailAttachment[] files,
        CancellationToken token)
    {
        if (!CanFetchAttachments(message) || files.Any(f => f.Section == null || message.Content?.Attachments.Contains(f) != true))
            throw new InvalidOperationException();
        int generation = _generation;
        var account = _account;
        var password = Password;
        if (password.Length == 0) password = (await _credentials.ReadAsync(account.Key,token)).Password ?? "";
        if (password.Length == 0 || generation != _generation) throw new InvalidOperationException();
        var id = message.Id[(account.Key.Length+1)..];
        var values = await Task.Run(async () =>
        {
            var results = new List<MailAttachment>();
            void Add(MailAttachment file, MimeEntity part)
            {
                if (!part.ContentType.MimeType.Equals(file.MediaType,StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Attachment type changed.");
                results.Add(file with { Data=MailContentReader.Decode(part) });
            }
            if (account.Protocol == MailProtocol.POP3)
            {
                using var client = _createPop3Client();
                await LoginAsync(client,account,password,token);
                var ids = await PopUidsAsync(client,token);
                var index = ids.IndexOf(id);
                if (index < 0) throw new InvalidOperationException("Message no longer exists.");
                using var mime = await client.GetMessageAsync(index,token);
                var parts = MailContentReader.Parts(mime.Body).ToDictionary(p=>p.Section,p=>p.Part,StringComparer.Ordinal);
                foreach(var f in files) Add(f,parts[f.Section!]);
                await client.DisconnectAsync(true,token);
            }
            else
            {
                using var client = _createClient();
                await LoginAsync(client,account,password,token);
                var inbox = (IImapFolder)client.Inbox;
                await inbox.OpenAsync(FolderAccess.ReadOnly,token);
                var pair = id.Split(':');
                if (pair.Length != 2 || !uint.TryParse(pair[0],out var epoch) || epoch != inbox.UidValidity ||
                    !uint.TryParse(pair[1], out var uid) || uid==0) throw new InvalidOperationException("Stale message identity.");
                foreach(var f in files)
                {
                    if (!System.Text.RegularExpressions.Regex.IsMatch(f.Section!, @"\A(?:[1-9][0-9]*(?:\.[1-9][0-9]*)*)?\z"))
                        throw new InvalidDataException("Invalid MIME section.");
                    using var part = await inbox.GetBodyPartAsync(new UniqueId(uid),f.Section!,token);
                    Add(f,part);
                }
                await client.DisconnectAsync(true,token);
            }
            return results.ToArray();
        },token);
        token.ThrowIfCancellationRequested();
        if (generation != _generation || !_running) throw new OperationCanceledException();
        return values;
    }
}
