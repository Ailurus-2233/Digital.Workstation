using DigitalWorkstation.Core.Abstractions.Contributions;

namespace DigitalWorkstation.Workstation;

public enum ToolViewPlacement { ActivityBar, AuxiliaryPanel, BottomPanel }

public sealed class WorkstationTool(ToolViewContribution feature)
{
    public string Id => feature.Id;
    public string Title => feature.Title;
    public string? IconPath => feature.IconPath;
    public IToolViewBadge? Badge => feature.Badge;
    public Type ViewType => feature.ViewType;
    public int Order => feature.Order;
    public bool AllowMove => true;
    public ToolViewPlacement Placement => feature.Role == FeatureRole.Notifications
        ? ToolViewPlacement.AuxiliaryPanel : ToolViewPlacement.ActivityBar;
}
