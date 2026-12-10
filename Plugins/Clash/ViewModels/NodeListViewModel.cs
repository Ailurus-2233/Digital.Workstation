using DigitalWorkstation.Clash.Resources;
using DigitalWorkstation.Clash.Services;
using Avalonia.Collections;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace DigitalWorkstation.Clash.ViewModels;

public sealed record StateFilter(NodeState? State)
{
    public bool Matches(Node node) => State == null || node.State == State;
    public override string ToString() => ClashResources.Text(State?.ToString() ?? "All");
}

public sealed partial class NodeListViewModel : ClashPanelViewModel
{
    private readonly List<Node> rows = [];
    private Subscription[]? subscriptions;
    private string? activeKey;
    private bool updatingSources;
    public DataGridCollectionView Nodes { get; }
    public StateFilter[] States { get; } = [new(null), .. Enum.GetValues<NodeState>().Select(s => new StateFilter(s))];

    [ObservableProperty] private object[] sources = [];
    [ObservableProperty] private object? selectedSource;
    [ObservableProperty] private StateFilter? selectedState;
    [ObservableProperty] private string? query;
    [ObservableProperty] private Node? selectedNode;

    public NodeListViewModel(ClashService service) : base(service)
    {
        Nodes = new DataGridCollectionView(rows);
        SelectedState = States[0];
    }

    public bool Measuring => Service.Operation == ClashOperation.Measuring;

    protected override void Refresh()
    {
        var settings = Service.Settings;
        var key = activeKey == settings.Selected ? SelectedNode?.Key : settings.Selected;
        activeKey = settings.Selected;
        if (subscriptions != settings.Sources)
        {
            var id = (SelectedSource as Subscription)?.Id;
            subscriptions = settings.Sources;
            updatingSources = true;
            Sources = [ClashResources.AllSources, .. subscriptions];
            SelectedSource = (object?)subscriptions.FirstOrDefault(s => s.Id == id) ?? Sources[0];
            updatingSources = false;
        }
        Filter(key);
        OnPropertyChanged(nameof(Measuring));
        MeasureCommand.NotifyCanExecuteChanged();
    }

    partial void OnSelectedSourceChanged(object? value) { if (!updatingSources) Filter(SelectedNode?.Key); }
    partial void OnSelectedStateChanged(StateFilter? value) => Filter(SelectedNode?.Key);
    partial void OnQueryChanged(string? value) => Filter(SelectedNode?.Key);

    private void Filter(string? key)
    {
        var term = Query?.Trim() ?? "";
        var visible = Service.Nodes.Where(n =>
            (SelectedSource is not Subscription source || n.Source.Id == source.Id) &&
            (SelectedState?.Matches(n) != false) &&
            (n.Name.Contains(term, StringComparison.OrdinalIgnoreCase) || n.Source.Name.Contains(term, StringComparison.OrdinalIgnoreCase))).ToList();
        if (!rows.SequenceEqual(visible))
        {
            rows.Clear();
            rows.AddRange(visible);
            Nodes.Refresh();
        }
        SelectedNode = rows.FirstOrDefault(n => n.Key == key) ?? rows.FirstOrDefault(n => n.Key == activeKey);
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task SelectAsync(Node node) => Service.Run(() => Service.Select(node), ClashOperation.SelectingNode);

    private bool CanMeasure() => !Service.Busy && Service.Nodes.Count > 0;
    [RelayCommand(CanExecute = nameof(CanMeasure))]
    private Task MeasureAsync() => Service.Run(Service.Measure, ClashOperation.Measuring);
}
