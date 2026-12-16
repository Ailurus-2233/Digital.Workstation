using DigitalWorkstation.Core.Abstractions.Layout;
using DigitalWorkstation.Core.Abstractions.Menus;
using DigitalWorkstation.Core.Framework.Layout;
using DigitalWorkstation.Core.Common.Events;
using DigitalWorkstation.Core.UIPackage;
using DigitalWorkstation.Workstation.Resources;

namespace DigitalWorkstation.Workstation.Menus;

/// <summary>
///     shell 预置的面板对齐项（视图菜单 Alignment 组，与 Panels 组之间由建树器插分隔线）：
///     点击发布 <see cref="SetPanelAlignmentEvent" />，主窗口写入 PanelAlignment 依赖属性整体切换布局模板
/// </summary>
[MenuGroup("shell.view", Group = "Alignment", GroupOrder = 200)]
public class ViewAlignmentMenus(IEventAggregator eventAggregator)
{
    [DigitalWorkstation.Core.Abstractions.Commands.Command(typeof(WorkstationResources), nameof(WorkstationResources.PanelAlignLeftTitle), Id = "panel.align.left", Order = 100, Icon = Icons.AlignLeft)]
    [MenuItem(typeof(WorkstationResources), nameof(WorkstationResources.PanelAlignLeftTitle), Order = 100, Icon = Icons.AlignLeft)]
    public void AlignLeft()
    {
        eventAggregator.GetEvent<SetPanelAlignmentEvent>().Publish(PanelAlignment.Left);
    }

    [DigitalWorkstation.Core.Abstractions.Commands.Command(typeof(WorkstationResources), nameof(WorkstationResources.PanelAlignRightTitle), Id = "panel.align.right", Order = 200, Icon = Icons.AlignRight)]
    [MenuItem(typeof(WorkstationResources), nameof(WorkstationResources.PanelAlignRightTitle), Order = 200, Icon = Icons.AlignRight)]
    public void AlignRight()
    {
        eventAggregator.GetEvent<SetPanelAlignmentEvent>().Publish(PanelAlignment.Right);
    }

    [DigitalWorkstation.Core.Abstractions.Commands.Command(typeof(WorkstationResources), nameof(WorkstationResources.PanelAlignCenterTitle), Id = "panel.align.center", Order = 300, Icon = Icons.AlignCenter)]
    [MenuItem(typeof(WorkstationResources), nameof(WorkstationResources.PanelAlignCenterTitle), Order = 300, Icon = Icons.AlignCenter)]
    public void AlignCenter()
    {
        eventAggregator.GetEvent<SetPanelAlignmentEvent>().Publish(PanelAlignment.Center);
    }

    [DigitalWorkstation.Core.Abstractions.Commands.Command(typeof(WorkstationResources), nameof(WorkstationResources.PanelAlignJustifyTitle), Id = "panel.align.justify", Order = 400, Icon = Icons.AlignJustify)]
    [MenuItem(typeof(WorkstationResources), nameof(WorkstationResources.PanelAlignJustifyTitle), Order = 400, Icon = Icons.AlignJustify)]
    public void AlignJustify()
    {
        eventAggregator.GetEvent<SetPanelAlignmentEvent>().Publish(PanelAlignment.Justify);
    }
}
