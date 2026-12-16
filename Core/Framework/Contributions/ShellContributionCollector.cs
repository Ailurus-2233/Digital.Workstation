using DigitalWorkstation.Core.Framework.Commands;
using DigitalWorkstation.Core.Abstractions.Services;
using DigitalWorkstation.Core.Services.Contributions;
using DigitalWorkstation.Core.Services.Settings;
using DigitalWorkstation.Core.Abstractions.Commands;
using DigitalWorkstation.Core.Abstractions.Contributions;
using DigitalWorkstation.Core.Abstractions.Menus;
using DigitalWorkstation.Core.Abstractions.Settings;
using DigitalWorkstation.Core.Common;
using DigitalWorkstation.Core.Framework.Settings;
using DigitalWorkstation.Core.Framework.Menus;

namespace DigitalWorkstation.Core.Framework.Contributions;

/// <summary>
///     贡献收集器：从容器收集模块注册的 shell 贡献，按元数据排序后供 shell 渲染
/// </summary>
public class ShellContributionCollector(ShellContributionCatalog catalog, SettingCatalog settings, ICommandDispatcher dispatcher)
{
    /// <summary>
    ///     收集全部工具视图贡献，按 <see cref="ToolViewContribution.Order" /> 升序；
    ///     三处 Bar 与钉住区的分派由消费方按 Placement/AllowMove 决定
    /// </summary>
    public IReadOnlyList<ToolViewContribution> GetToolViews()
    {
        // 只读取显式登记且所属模块准备成功的贡献；空集合不触发具体类兜底。
        return
        [
            .. catalog.Get<ToolViewContribution>()
                .OrderBy(view => view.Order)
        ];
    }

    /// <summary>
    ///     收集模块贡献的全部 MainContent 主视图
    /// </summary>
    public FeatureViews GetFeatureViews() => FeatureViews.Create(GetToolViews(), GetMainViews());

    public IReadOnlyList<IMainViewContribution> GetMainViews()
    {
        return catalog.Get<IMainViewContribution>().ToArray();
    }

    /// <summary>
    ///     收集全部菜单贡献（不过滤不排序；分组排序与建树由 <see cref="Menus.MenuTreeBuilder" /> 负责）
    /// </summary>
    public IReadOnlyList<IMenuItemContribution> GetMenuItems()
    {
        return catalog.Get<IMenuItemContribution>()
            .Where(item => item is not ReflectedMenuItemContribution menu || commands.Any(c => c.Id == menu.CommandId))
            .OrderBy(item => (item as ReflectedMenuItemContribution)?.CommandId, StringComparer.Ordinal)
            .ToArray();
    }

    public IReadOnlyList<MenuItemViewModel> GetMenuBarItems() =>
        MenuTreeBuilder.Build(GetMenuItems()).Select(node => MenuItemViewModel.FromSubmenu(node, isTopLevel: true)).ToArray();

    private IReadOnlyList<ICommandContribution> commands = [];
    public IReadOnlyList<ICommandContribution> GetCommands() => commands;

    internal void PrepareCommands(WorkspaceNavigation navigation)
    {
        var items = new List<ICommandContribution>();
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        void Update(ViewActivity activity) =>
            dispatcher.SetContext(new(activity.FeatureId, activity.ViewId, activity.DocumentId));
        navigation.Changed += Update;
        Update(navigation.Current);
        foreach (var feature in GetFeatureViews().Features)
        {
            var command = new FeatureCommand(feature, dispatcher);
            ids.Add(command.Id);
            dispatcher.Register(command.Id, async (_, token) =>
            {
                token.ThrowIfCancellationRequested();
                var result = await navigation.OpenFeatureAsync(feature.Id);
                return result is Abstractions.Services.NavigationResult.Opened or Abstractions.Services.NavigationResult.Activated;
            });
            items.Add(command);
        }
        foreach (var item in catalog.Get<ICommandContribution>())
        {
            if (string.IsNullOrWhiteSpace(item.Id) || !ids.Add(item.Id))
            {
                Logger.Warning($"Invalid or duplicate command {item.Id}", nameof(ShellContributionCollector));
                continue;
            }
            if (item is ReflectedCommandContribution reflected) dispatcher.Register(item.Id, reflected.Invoke);
            else
            {
                dispatcher.Register(item.Id, (_, _) => item.ExecuteAsync(), _ => item.Command.CanExecute(null));
                items.Add(new DispatchedCommand(item, dispatcher));
                continue;
            }
            items.Add(item);
        }
        commands = items.OrderBy(item => item.Order).ThenBy(item => item.Title, StringComparer.Ordinal).ToArray();
    }

    /// <summary>
    ///     收集全部状态栏项，按 <see cref="IStatusBarItemContribution.Order" /> 升序
    /// </summary>
    public IReadOnlyList<IStatusBarItemContribution> GetStatusBarItems()
    {
        return catalog.Get<IStatusBarItemContribution>()
            .OrderBy(item => item.Order)
            .ToArray();
    }

    /// <summary>
    ///     设置页与设置读取服务共享同一有效声明目录。
    /// </summary>
    public IReadOnlyList<SettingGroupContribution> GetSettingGroups() => settings.GetGroups();

    public IReadOnlyList<SettingItemContribution> GetSettingItems() => settings.GetItems();
}


/// <summary>代码注册的命令与声明式命令共用同一个调度入口和最终手势。</summary>
internal sealed class DispatchedCommand : ICommandContribution, IBoundGesture
{
    private readonly ICommandContribution source;
    private readonly ICommandDispatcher dispatcher;

    public DispatchedCommand(ICommandContribution source, ICommandDispatcher dispatcher)
    {
        this.source = source;
        this.dispatcher = dispatcher;
        var command = ReflectedCommandContribution.BindCommand(dispatcher, source.Id);
        source.Command.CanExecuteChanged += (_, _) => command.RaiseCanExecuteChanged();
        Command = command;
    }

    public string Id => source.Id;
    public string Title => source.Title;
    public bool ShowInPalette => source.ShowInPalette;
    public string Keywords => source.Keywords;
    public string? IconPath => source.IconPath;
    public int Order => source.Order;
    public string? Gesture { get; set; }
    public IReadOnlyList<ShortcutContribution> Shortcuts => source.Shortcuts;
    public System.Windows.Input.ICommand Command { get; }
    public async Task<bool> ExecuteAsync() => await dispatcher.ExecuteAsync(Id) == CommandResult.Succeeded;
}

internal sealed class FeatureCommand(FeatureContribution feature, ICommandDispatcher dispatcher) : ICommandContribution, IBoundGesture
{
    public string Id => $"Feature.Open.{feature.Id}";
    public string Title => feature.Title;
    public string Keywords => feature.Keywords;
    public string? Gesture { get; set; }
    public IReadOnlyList<ShortcutContribution> Shortcuts { get; } = feature.Role == FeatureRole.Settings
        ? [new($"Feature.Open.{feature.Id}", "Primary+OemComma", ShortcutScope.Application)] : [];
    public string? IconPath => feature.IconPath;
    public int Order => feature.Order;
    public System.Windows.Input.ICommand Command { get; } =
        ReflectedCommandContribution.BindCommand(dispatcher, $"Feature.Open.{feature.Id}");
    public async Task<bool> ExecuteAsync() => await dispatcher.ExecuteAsync(Id) == CommandResult.Succeeded;
}
