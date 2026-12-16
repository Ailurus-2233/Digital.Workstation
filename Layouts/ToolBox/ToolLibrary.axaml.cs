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
    private readonly Dictionary<string, IMainViewContribution> _main = [];
    private readonly Dictionary<string, string> _details = [];
    private readonly Dictionary<string, string> _titles = [];
    private const string Settings = WellKnownViews.Settings;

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
            if (main.IsDefaultDetail && main.FeatureId is { } owner) _details[owner] = main.Id;
        }
        foreach (var tool in collector.GetToolViews())
        {
            _types[tool.Id] = tool.ViewType;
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
        SettingsButton.IsVisible = _types.ContainsKey(Settings);
        events.GetEvent<ReturnHomeEvent>().Subscribe(ReturnHome);
        Render();
    }

    private Control View(string id) => _navigation.Resolve(id, _types[id], _documents.GetValueOrDefault(id));

    private long _selection;

    public async Task<WorkspaceNavigationResult> PresentAsync(string viewId, DocumentRequest? document, Func<bool> current)
    {
        if (!_main.TryGetValue(viewId, out var main)) return WorkspaceNavigationResult.NotFound;
        var owner = main.FeatureId ?? viewId;
        if (!_types.ContainsKey(owner)) return WorkspaceNavigationResult.NotFound;
        var previous = _documents.GetValueOrDefault(viewId);
        var selection = _selection;
        if (previous != null && previous.DocumentId != document?.DocumentId &&
            !await ConfirmReplacementAsync(viewId)) return WorkspaceNavigationResult.Cancelled;
        if (!current() || selection != _selection || !ReferenceEquals(previous, _documents.GetValueOrDefault(viewId)))
            return WorkspaceNavigationResult.Cancelled;

        var existing = _navigation.Contains(viewId, document?.DocumentId);
        var candidate = _navigation.Resolve(viewId, main.ViewType, document);
        if (document != null)
        {
            if (previous?.DocumentId == document.DocumentId &&
                TabEditing.GetEditor(candidate) is not { HasUnsavedChanges: true } &&
                TabEditing.GetEditor(candidate)?.PendingSave is not { IsCompleted: false })
                candidate.DataContext = document.Model;
            _documents[viewId] = document;
        }
        else _documents.Remove(viewId);
        if (main.FeatureId != null) _details[owner] = viewId;
        Open(owner);
        if (previous != null && previous.DocumentId != document?.DocumentId)
            _navigation.Release(viewId, previous.DocumentId);
        return existing ? WorkspaceNavigationResult.Activated : WorkspaceNavigationResult.Opened;
    }

    private async Task<bool> ConfirmReplacementAsync(string id)
    {
        var page = View(id);
        var editor = TabEditing.GetEditor(page);
        if (editor == null || (!editor.HasUnsavedChanges && editor.PendingSave is not { IsCompleted: false })) return true;
        if (TopLevel.GetTopLevel(this) is not Window owner) return false;
        return await ConfirmEditorsAsync(owner, [page]);
    }

    public async Task<bool> CloseDocumentsAsync(string id)
    {
        if (!_documents.TryGetValue(id, out var old)) return true;
        if (!await ConfirmReplacementAsync(id) || !ReferenceEquals(old, _documents.GetValueOrDefault(id))) return false;
        _documents.Remove(id);
        var owner = _main[id].FeatureId;
        if (owner != null && _details.GetValueOrDefault(owner) == id) _details.Remove(owner);
        if (_current == owner) Render();
        _navigation.Release(id, old.DocumentId);
        return true;
    }

    internal Task<bool> ConfirmExitAsync(Window owner) => ConfirmEditorsAsync(owner, _navigation.Views);

    private static async Task<bool> ConfirmEditorsAsync(Window owner, IEnumerable<Control> pages)
    {
        var discarded = new Dictionary<IEditableTab, long>();
        while (true)
        {
            var editor = pages.Select(TabEditing.GetEditor).OfType<IEditableTab>()
                .FirstOrDefault(item => item.PendingSave is { IsCompleted: false } ||
                    item.HasUnsavedChanges && (!discarded.TryGetValue(item, out var version) || version != item.DraftVersion));
            if (editor == null) return true;
            if (editor.PendingSave is { IsCompleted: false } pending)
            {
                await pending;
                continue;
            }
            var version = editor.DraftVersion;
            var choice = await TabCloseDialog.ShowAsync(owner, owner.Title ?? "", editor.ClosePrompt);
            if (choice == TabCloseChoice.Cancel) return false;
            if (version != editor.DraftVersion || editor.PendingSave is { IsCompleted: false }) continue;
            if (choice == TabCloseChoice.Discard) discarded[editor] = version;
            else if (!await editor.SaveChangesAsync() || editor.HasUnsavedChanges) return false;
        }
    }

    internal void Disconnect()
    {
        Detail.Content = ToolList.Content = null;
        _documents.Clear();
    }
    internal (string? Feature, string? View) GetActiveContext() =>
        (_current, _current == null ? null : _details.GetValueOrDefault(_current) ?? _current);

    internal void Open(string? id)
    {
        if (id != null && !_types.ContainsKey(id)) return;
        _selection++;
        _current = id;
        RailSearch.Text = "";
        Render();
    }

    private void Render()
    {
        HomeButton.Classes.Set("active", _current == null);
        SettingsButton.Classes.Set("active", _current == Settings);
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

    public sealed partial class Entry(ToolViewContribution tool) : ObservableObject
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
