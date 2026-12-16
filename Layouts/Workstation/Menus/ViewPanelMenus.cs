using DigitalWorkstation.Core.Abstractions.Menus;
using DigitalWorkstation.Core.Common.Events;
using DigitalWorkstation.Core.UIPackage;
using DigitalWorkstation.Workstation.Resources;

namespace DigitalWorkstation.Workstation.Menus;

/// <summary>
///     shell 预置的面板显隐切换项（视图菜单 Panels 组）：
///     点击发布 <see cref="TogglePanelVisibilityEvent" />，与快捷键走同一状态转换
/// </summary>
[MenuGroup("shell.view", typeof(WorkstationResources), nameof(WorkstationResources.MenuViewTitle), Group = "Panels", GroupOrder = 100, Order = 200)]
public class ViewPanelMenus(IEventAggregator eventAggregator)
{
    [MenuItem(typeof(WorkstationResources), nameof(WorkstationResources.ToggleSideBarTitle), CommandId = "panel.left.toggle", Order = 100, Icon = Icons.PanelLeft)]
    public void ToggleSideBar()
    {
        eventAggregator.GetEvent<TogglePanelVisibilityEvent>().Publish(TogglePanelTarget.SideBar);
    }

    [MenuItem(typeof(WorkstationResources), nameof(WorkstationResources.ToggleBottomPanelTitle), CommandId = "panel.bottom.toggle", Order = 200, Icon = Icons.PanelBottom)]
    public void ToggleBottomPanel()
    {
        eventAggregator.GetEvent<TogglePanelVisibilityEvent>().Publish(TogglePanelTarget.BottomPanel);
    }

    [MenuItem(typeof(WorkstationResources), nameof(WorkstationResources.ToggleAuxiliaryPanelTitle), CommandId = "panel.right.toggle", Order = 300, Icon = Icons.PanelRight)]
    public void ToggleAuxiliaryPanel()
    {
        eventAggregator.GetEvent<TogglePanelVisibilityEvent>().Publish(TogglePanelTarget.AuxiliaryPanel);
    }
}
