using NavigationResult = DigitalWorkstation.Core.Abstractions.Services.NavigationResult;
using DigitalWorkstation.Core.Framework.Windows;
using DigitalWorkstation.Core.Abstractions.Contributions;
using DigitalWorkstation.Core.Abstractions.Services;
using DigitalWorkstation.Core.Framework.Layout;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;

using DigitalWorkstation.Core.Abstractions.Regions;
using DigitalWorkstation.Core.Common.Events;
using DigitalWorkstation.Core.Framework.Contributions;

namespace DigitalWorkstation.ToolBox;

// 工具箱在同一工作区内组合工具列表与详情。
public partial class ToolLibrary : UserControl, ILayoutNavigator
{
    private string? _notices;
    private IEventAggregator? _events;
    private readonly Dictionary<string, IMainViewContribution> _main = [];
    private readonly Dictionary<string, string> _details = [];
    private readonly Dictionary<string, string> _titles = [];
    private string? Settings => _main.Values.SingleOrDefault(view => view.Role == FeatureRole.Settings)?.Id;

    private readonly List<Entry> _tools = [];
    private readonly Dictionary<string, Type> _types = [];
    private readonly Dictionary<string, DocumentRequest> _documents = [];
    private WorkspaceNavigation _navigation = null!;
    private bool _collapsed;
    private string? _current;

    public ToolLibrary() => InitializeComponent();

    internal void Connect(ShellContributionCollector collector, IContainerProvider provider, IEventAggregator events)
    {
        _navigation = provider.Resolve<WorkspaceNavigation>();
        _navigation.Bind(this);
        foreach (var main in collector.GetMainViews())
        {
            _types[main.Id] = main.ViewType;
            _titles[main.Id] = main.Title;
            _main[main.Id] = main;
        }
        var catalog = collector.GetFeatureViews();
        foreach (var tool in catalog.Features.Where(feature => !_main.ContainsKey(feature.Id)))
        {
            _types[tool.Id] = catalog.Views.Single(view => view.FeatureId == tool.Id && view.Kind == ViewKind.Primary).ViewType;
            _titles[tool.Id] = tool.Title;
            if (tool.Role == FeatureRole.Notifications)
            {
                _notices = tool.Id;
                NoticeButton.DataContext = tool.Badge;
                continue;
            }
            _tools.Add(new Entry(tool));
        }
        NoticeButton.IsVisible = _notices != null;
        SettingsButton.IsVisible = Settings != null;
        _events = events;
        events.GetEvent<ReturnHomeEvent>().Subscribe(ReturnHome);
        Render();
    }

    private Control View(string id) => _navigation.Resolve(id, _types[id], _documents.GetValueOrDefault(id));

    private long _selection;

    public string PresentationSlot(string viewId, string? documentId) => _main[viewId].FeatureId ?? viewId;
    public Task<NavigationResult> ShowFeatureAsync(string id)
    {
        Open(id);
        return Task.FromResult(NavigationResult.Opened);
    }

    public async Task<NavigationResult> PresentAsync(string viewId, DocumentRequest? document, Func<bool> current)
    {
        if (!_main.TryGetValue(viewId, out var main)) return NavigationResult.NotFound;
        var owner = main.FeatureId ?? viewId;
        if (!_types.ContainsKey(owner)) return NavigationResult.NotFound;
        var previous = _documents.GetValueOrDefault(viewId);
        var selection = _selection;
        bool Valid() => current() && selection == _selection && ReferenceEquals(previous, _documents.GetValueOrDefault(viewId));
        var replacing = previous != null && previous.DocumentId != document?.DocumentId;
        async Task Commit()
        {
            if (document != null) _documents[viewId] = document;
            else _documents.Remove(viewId);
            if (main.FeatureId != null) _details[owner] = viewId;
            Open(owner);
            if (replacing) await _navigation.ReleaseAsync(viewId, previous!.DocumentId);
        }
        if (replacing)
        {
            var target = new CloseTarget(View(viewId), previous!.Title);
            if (!await _navigation.Closing.ExecuteAsync([target], CloseReason.Replace, ConfirmAsync, Valid, Commit))
                return NavigationResult.Cancelled;
        }
        else
        {
            if (!Valid()) return NavigationResult.Cancelled;
            await Commit();
        }
        return NavigationResult.Opened;
    }

    private Task<TabCloseChoice> ConfirmAsync(string title, string message) =>
        TopLevel.GetTopLevel(this) is Window owner ? TabCloseDialog.ShowAsync(owner, title, message)
            : Task.FromResult(TabCloseChoice.Cancel);

    public Task<bool> CloseAsync(string id, string? documentId, bool all)
    {
        var old = _documents.GetValueOrDefault(id);
        if (!_main.TryGetValue(id, out var main) || (all ? old == null : old?.DocumentId != documentId))
            return Task.FromResult(false);
        var page = View(id);
        return _navigation.Closing.ExecuteAsync([new CloseTarget(page, old?.Title ?? main.Title)],
            all ? CloseReason.Batch : CloseReason.Single, ConfirmAsync,
            () => ReferenceEquals(old, _documents.GetValueOrDefault(id)) && _navigation.Views.Contains(page),
            async () =>
            {
                _documents.Remove(id);
                var owner = main.FeatureId;
                if (owner != null && _details.GetValueOrDefault(owner) == id) _details.Remove(owner);
                if (_current == id) Open(null);
                else if (_current == owner) Render();
                await _navigation.ReleaseAsync(id, old?.DocumentId);
            });
    }

    internal Task<bool> ConfirmExitAsync(Window owner)
    {
        var pages = _navigation.Views.ToArray();
        return _navigation.Closing.ExecuteAsync(pages.Select(page => new CloseTarget(page, owner.Title ?? "")).ToArray(),
            CloseReason.Exit, ConfirmAsync, () => pages.SequenceEqual(_navigation.Views), () => Task.CompletedTask);
    }

    internal void Disconnect()
    {
        Detail.Content = ToolList.Content = null;
        _events?.GetEvent<ReturnHomeEvent>().Unsubscribe(ReturnHome);
        _documents.Clear();
    }
    internal (string? Feature, string? View) GetActiveContext() =>
        (_navigation.Current.FeatureId, _navigation.Current.ViewId);

    internal void Open(string? id)
    {
        if (id != null && !_types.ContainsKey(id)) return;
        _selection++;
        _current = id;
        if (id != null && !_details.ContainsKey(id))
        {
            var detail = _main.Values.FirstOrDefault(view => view.FeatureId == id && view.IsDefaultDetail);
            if (detail != null) _details[id] = detail.Id;
        }
        RailSearch.Text = "";
        Render();
    }

    private void Render()
    {
        HomeButton.Classes.Set("active", _current == null);
        SettingsButton.Classes.Set("active", Settings != null && _current == Settings);
        NoticeButton.Classes.Set("active", _notices != null && _current == _notices);
        Home.IsVisible = _current == null;
        Workspace.IsVisible = !Home.IsVisible;
        foreach (var entry in _tools) entry.IsSelected = entry.Id == _current;
        UpdateResults();

        Heading.Text = _current == null ? "" : _titles[_current];
        ListPane.IsVisible = _current != null && _main.Values.Any(view => view.FeatureId == _current);
        ToolList.Content = ListPane.IsVisible ? View(_current!) : null;
        var detail = ListPane.IsVisible ? _details.GetValueOrDefault(_current!) : _current;
        Detail.Content = detail == null ? null : View(detail);
        DetailHint.IsVisible = ListPane.IsVisible && Detail.Content == null;
        _navigation.ReportActive(this, detail ?? _current, detail == null ? null : _documents.GetValueOrDefault(detail)?.DocumentId);
    }
    private void ToggleRail(object? sender, RoutedEventArgs e) => SetCollapsed(!_collapsed);

    private void SetCollapsed(bool collapsed)
    {
        _collapsed = collapsed;
        Rail.Classes.Set("compact", collapsed);
        var caption = collapsed ? "展开工具栏" : "收起工具栏";
        ToolTip.SetTip(RailToggle, caption);
        Avalonia.Automation.AutomationProperties.SetName(RailToggle, caption);
        if (collapsed) RailSearch.Text = "";
        UpdateResults();
    }

    private void ReturnHome() => Open(null);
    private void GoHome(object? sender, RoutedEventArgs e) => ReturnHome();
    private void ShowNotices(object? sender, RoutedEventArgs e) => Open(_notices);
    private void ShowSettings(object? sender, RoutedEventArgs e) => Open(Settings);
    private void OpenTool(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: Entry entry }) Open(entry.Id);
    }

    private void ShowToolSearch(object? sender, RoutedEventArgs e) => FindTool();

    public void FindTool()
    {
        if (_collapsed) SetCollapsed(false);
        RailSearch.Focus();
        RailSearch.SelectAll();
    }

    private void Filter(object? sender, TextChangedEventArgs e) => UpdateResults();

    private Entry[] Matches()
    {
        var query = RailSearch.Text?.Trim() ?? "";
        return _tools.Where(entry => entry.Keywords.Contains(query, StringComparison.OrdinalIgnoreCase)).ToArray();
    }

    private void UpdateResults()
    {
        var matches = Matches();
        Links.ItemsSource = Cards.ItemsSource = matches;
        NoCards.IsVisible = matches.Length == 0;
        NoLinks.IsVisible = !_collapsed && matches.Length == 0;
        NoCards.Text = _tools.Count == 0 ? "当前未加载工具，请在设置中检查插件。" : "没有匹配的工具，按 Esc 清空搜索。";
    }

    private void SearchKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && Matches().FirstOrDefault() is { } match)
        {
            e.Handled = true;
            Open(match.Id);
        }
        else if (e.Key == Key.Escape && sender is TextBox search)
        {
            e.Handled = true;
            search.Text = "";
        }
    }

    public sealed partial class Entry(FeatureContribution tool) : ObservableObject
    {
        private static readonly Geometry DefaultIcon = StreamGeometry.Parse(DigitalWorkstation.Core.UIPackage.Icons.DashBoard);
        public string Id => tool.Id;
        public string Title => tool.Title;
        public Geometry Icon { get; } = tool.IconPath is { } icon ? StreamGeometry.Parse(icon) : DefaultIcon;
        [ObservableProperty] private bool _isSelected;
        public bool UsesSecondaryColor => tool.Order % 20 == 0;
        public string Description => tool.Description;
        public string Keywords => $"{Title} {Id} {Description} {tool.Keywords}";
    }
}
