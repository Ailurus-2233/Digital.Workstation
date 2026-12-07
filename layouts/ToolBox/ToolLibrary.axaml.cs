using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using DigitalWorkstation.Core.Abstractions.Contributions;
using DigitalWorkstation.Core.Abstractions.Regions;
using DigitalWorkstation.Core.Common.Events;
using DigitalWorkstation.Core.Framework.Contributions;

namespace DigitalWorkstation.ToolBox;

// 工具箱在同一工作区内组合工具列表与详情。
public partial class ToolLibrary : UserControl
{
    private const string Mail = "mail-reader.inbox";
    private const string Message = "mail-reader.message";
    private const string Clash = "clash.nodes";
    private const string Nodes = "clash.node-list";
    private const string Notices = "notify-panel.notifications";
    private const string Settings = WellKnownViews.Settings;

    private readonly List<Entry> _tools = [];
    private readonly Dictionary<string, Type> _types = [];
    private readonly Dictionary<string, Control> _instances = [];
    private IContainerProvider _provider = null!;
    private bool _collapsed;
    private string? _current;

    public ToolLibrary() => InitializeComponent();

    internal void Connect(ShellContributionCollector collector, IContainerProvider provider, IEventAggregator events)
    {
        _provider = provider;
        foreach (var main in collector.GetMainViews()) _types[main.Id] = main.ViewType;
        foreach (var tool in collector.GetToolViews())
        {
            _types[tool.Id] = tool.ViewType;
            if (tool.Id == Notices)
            {
                NoticeButton.DataContext = tool.Badge;
                continue;
            }
            _tools.Add(new Entry(tool));
        }
        NoticeButton.IsVisible = _types.ContainsKey(Notices);
        SettingsButton.IsVisible = _types.ContainsKey(Settings);
        events.GetEvent<OpenMainViewEvent>().Subscribe(OpenMainView);
        events.GetEvent<OpenMainDocumentEvent>().Subscribe(ReadMessage);
        events.GetEvent<CloseMainDocumentsEvent>().Subscribe(ClearMessage);
        events.GetEvent<ReturnHomeEvent>().Subscribe(ReturnHome);
        Render();
    }

    private Control View(string id)
    {
        if (!_instances.TryGetValue(id, out var view))
            _instances[id] = view = (Control)_provider.Resolve(_types[id]);
        return view;
    }

    private void OpenMainView(string id)
    {
        if (id == Nodes) Open(Clash);
        if (id == Settings) Open(Settings);
    }

    private void ReadMessage(MainDocument document)
    {
        if (document.ViewId != Message || !_types.ContainsKey(Message)) return;
        // 新邮件从正文开头读；切换工具再回来时复用当前阅读页。
        _instances.Remove(Message);
        View(Message).DataContext = document.Model;
        Open(Mail);
    }

    private void ClearMessage(string id)
    {
        if (id != Message) return;
        _instances.Remove(Message);
        if (_current == Mail) Render();
    }

    private void Open(string? id)
    {
        if (id != null && !_types.ContainsKey(id)) return;
        _current = id;
        RailSearch.Text = "";
        Render();
    }

    private void Render()
    {
        HomeButton.Classes.Set("active", _current == null);
        SettingsButton.Classes.Set("active", _current == Settings);
        NoticeButton.Classes.Set("active", _current == Notices);
        Home.IsVisible = _current == null;
        Workspace.IsVisible = !Home.IsVisible;
        foreach (var entry in _tools) entry.IsSelected = entry.Id == _current;
        UpdateResults();

        Heading.Text = _current switch
        {
            Settings => "设置",
            Notices => "通知",
            _ => _tools.Find(t => t.IsSelected)?.Title
        };
        ListPane.IsVisible = _current is Mail or Clash;
        ToolList.Content = ListPane.IsVisible ? View(_current!) : null;
        Detail.Content = _current switch
        {
            null => null,
            Mail => _instances.GetValueOrDefault(Message),
            Clash => _types.ContainsKey(Nodes) ? View(Nodes) : null,
            _ => View(_current)
        };
        MailHint.IsVisible = _current == Mail && Detail.Content == null;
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
    private void ShowNotices(object? sender, RoutedEventArgs e) => Open(Notices);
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
        public IBrush Tint => Id == Clash ? Brushes.Turquoise : Brushes.LightSkyBlue;
        public string Description => Id switch
        {
            Mail => "浏览收件箱，在列表旁阅读邮件正文",
            Clash => "管理订阅、筛选节点和测试延迟",
            _ => ""
        };
        public string Keywords => $"{Title} {Id} {Description} " + (Id switch
        {
            Mail => "邮件 收件箱 正文 邮箱 收信 email inbox",
            Clash => "网络 代理 订阅 节点 测试延迟 测速 proxy",
            _ => ""
        });
    }
}
