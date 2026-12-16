using DigitalWorkstation.Core.Framework.Commands;
using DigitalWorkstation.Core.Abstractions.Commands;
using DigitalWorkstation.Core.Abstractions.Layout;
using DigitalWorkstation.Core.Framework.Startup;
using DigitalWorkstation.Core.Services.Lifecycle;
using DigitalWorkstation.Core.Services;
using DigitalWorkstation.Core.Services.Contributions;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using DigitalWorkstation.Core.Abstractions.Settings;
using DigitalWorkstation.Core.Abstractions.WindowManager;
using DigitalWorkstation.Core.Common;
using DigitalWorkstation.Core.Framework.Contributions;
using DigitalWorkstation.Core.Framework.Layout;
using DigitalWorkstation.Core.Framework.Windows;
using DigitalWorkstation.Core.Framework.Settings;
using DigitalWorkstation.Core.Common.Events;
using DigitalWorkstation.Core.UIPackage;
using DigitalWorkstation.Core.Resource;
using Prism.DryIoc;

namespace DigitalWorkstation.Core.Framework;

public abstract class FrameworkApplication : PrismApplication
{
    private IEventAggregator? _eventAggregator;
    private IMainWindowManager? _windowManager;
    private bool _isShuttingDown;
    private bool _splashVisible;
    private ApplicationLifetimeService Lifetime => Container.Resolve<ApplicationLifetimeService>();
    private CancellationTokenSource _startup => Lifetime.Startup;

    public override void Initialize()
    {
        Styles.AddRange(new WorkstationTheme());
        base.Initialize();
    }

    /// <summary>
    ///     框架初始化完成后执行启动序列：初始化核心服务 → 逐模块异步加载 → 就绪后显示主窗口。
    ///     不调用 base：base 会把尚未完成模块加载的 MainWindow 直接设为桌面生命周期主窗口
    /// </summary>
    public override void OnFrameworkInitializationCompleted()
    {
        _ = RunStartupSequenceAsync();
    }

    /// <summary>
    ///     覆盖原有的方法，阻止 base 在框架初始化阶段直接显示 MainWindow；
    ///     主窗口由启动序列在全部模块就绪后显示
    /// </summary>
    protected override void OnInitialized()
    {
    }

    /// <summary>
    ///     抑制 Prism 同步 InitializeModules 一次性加载；模块改由启动序列逐模块异步加载
    /// </summary>
    protected override void InitializeModules()
    {
    }

    /// <summary>
    ///     供子类提供启动台窗口；模块加载进度与失败决策均经启动台呈现
    /// </summary>
    protected abstract Window CreateSplashWindow();

    /// <summary>
    ///     启动序列：初始化核心服务 → 逐模块异步加载并发布进度 → 就绪后自动收尾（关闭启动台、显示工作区）。
    ///     单模块失败时发布失败事件并等待启动台"继续（跳过该模块）/退出"决策
    /// </summary>
    private async Task RunStartupSequenceAsync()
    {
        try
        {
            var eventAggregator = _eventAggregator!;
            var progressEvent = eventAggregator.GetEvent<StartupProgressEvent>();

            // 先让启动台完成一次渲染，再准备布局和内置模块。

            Lifetime.Begin((IClassicDesktopStyleApplicationLifetime)ApplicationLifetime!);
            var splash = CreateSplashWindow();
            Lifetime.AttachSplash(splash);
            _startup.Token.Register(() => _isShuttingDown = true);
            // 启动台没有工作区 owner，不走要求主窗口已挂接的业务窗口管理器。
            splash.Show();
            _splashVisible = true;
            progressEvent.Publish(new StartupProgress(StartupPhase.CoreServices, null, 0, 0));
            var moduleCatalog = Container.Resolve<IModuleCatalog>();
            await Avalonia.Threading.Dispatcher.UIThread.InvokeAsync(() => { }, Avalonia.Threading.DispatcherPriority.Background);
            if (_isShuttingDown || !await PrepareWorkspaceAsync(moduleCatalog)) return;
            moduleCatalog.Initialize();

            var coordinator = Container.Resolve<StartupCoordinator>();
            if (!await coordinator.StartAsync(moduleCatalog, BuiltIns,
                    WaitForFailureActionAsync, _startup.Token)) return;

            // 阶段 3：就绪——启动台关闭、工作区显示
            var total = coordinator.Total;
            Container.Resolve<ShellContributionCatalog>().PrepareUnowned();
            Container.Resolve<ShellContributionCollector>().PrepareCommands(Container.Resolve<WorkspaceNavigation>());
            var window = CurrentLayout.CreateMainWindow(Container);
            _workspace = window;
            WorkspaceBounds? bounds = null;
            Lifetime.Bind(window, async () =>
            {
                try { bounds?.Dispose(); }
                catch (Exception error) { Logger.Error(error, "Window snapshot failed", nameof(FrameworkApplication)); }
                try { await Container.Resolve<WorkspaceNavigation>().DisposeAsync(); }
                finally { (CurrentLayout as ILayoutBinder)?.Unbind(window); }
            });
            _windowManager!.AttachMainWindow(window);
            if (CurrentLayout is ILayoutBinder binder) binder.Bind(window, Container);
            if (_isShuttingDown || Lifetime.State != DigitalWorkstation.Core.Abstractions.Services.ApplicationState.Starting) return;
            if (Attribute.GetCustomAttribute(CurrentLayout.GetType(), typeof(LayoutAttribute)) is LayoutAttribute layout)
                bounds = new WorkspaceBounds(window, layout.Id, Container.Resolve<DigitalWorkstation.Core.Services.Persistence.ConfigurationPersistence>());
            Lifetime.Ready();
            progressEvent.Publish(new StartupProgress(StartupPhase.Ready, null, total, total));
            _splashVisible = false;
            if (splash is IStartupWindowTransition transition)
                await transition.FinishAsync();
            if (!_isShuttingDown && Lifetime.State == DigitalWorkstation.Core.Abstractions.Services.ApplicationState.Ready)
            {
                ShowMainWindow();
                splash.Close();
            }
        }
        catch (Exception ex)
        {
            Logger.Fatal(ex, "Startup sequence failed");
            if (Lifetime.State == DigitalWorkstation.Core.Abstractions.Services.ApplicationState.Starting &&
                _splashVisible && _eventAggregator != null)
            {
                var decision = WaitForFailureActionAsync(_eventAggregator);
                _eventAggregator.GetEvent<ModuleLoadFailedEvent>().Publish(
                    new ModuleLoadFailure("Host", 0, 0, ex.GetBaseException().Message, CanContinue: false));
                try { await decision; }
                catch (OperationCanceledException) when (_isShuttingDown) { return; }
            }
            await Lifetime.RequestExitAsync();
        }
    }

    /// <summary>
    ///     等待启动台发布"继续/退出"决策；返回 true 表示继续（跳过失败模块）
    /// </summary>
    private async Task<bool> WaitForFailureActionAsync(IEventAggregator eventAggregator)
    {
        var actionEvent = eventAggregator.GetEvent<StartupFailureActionEvent>();
        var completion = new TaskCompletionSource<StartupFailureAction>(TaskCreationOptions.RunContinuationsAsynchronously);
        var token = actionEvent.Subscribe(action => completion.TrySetResult(action));
        using var cancellation = _startup.Token.Register(() => completion.TrySetCanceled());
        try { return await completion.Task == StartupFailureAction.Continue; }
        finally { actionEvent.Unsubscribe(token); }
    }

    protected BuiltInCatalog BuiltIns => _builtIns ??= new BuiltInCatalog(GetType().Assembly);
    private BuiltInCatalog? _builtIns;
    private Window? _workspace;
    protected abstract ILayout CurrentLayout { get; }
    protected abstract Task<bool> PrepareWorkspaceAsync(IModuleCatalog catalog);

    protected async Task<bool> ConfirmStartupFailureAsync(string name, string message)
    {
        var action = WaitForFailureActionAsync(_eventAggregator!);
        _eventAggregator!.GetEvent<ModuleLoadFailedEvent>().Publish(new ModuleLoadFailure(name, 0, 1, message));
        if (await action) return true;
        await Lifetime.RequestExitAsync();
        return false;
    }

    private void ShowMainWindow()
    {
        if (_workspace is not Window window ||
            ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime lifetime) return;
        lifetime.MainWindow = window;
        _windowManager?.ShowMainWindow();

    }

    /// <summary>
    ///     注册框架所需要的服务
    /// </summary>
    /// <param name="containerRegistry">
    ///     Prism 容器注册接口
    /// </param>
    private void RegisterFrameworkServices(IContainerRegistry containerRegistry)
    {
        IoC.Initialize(containerRegistry, Container);
        
        BasicServices.Register(containerRegistry);
        containerRegistry.RegisterSingleton<ExtensionLoadCatalog>();
        containerRegistry.RegisterSingleton<StartupCoordinator>();
        containerRegistry.RegisterSingleton<BuiltInModuleLoader>();
        containerRegistry.RegisterSingleton<PluginLoader>();
        containerRegistry.RegisterSingleton<ApplicationLifetimeService>();
        containerRegistry.RegisterSingleton(typeof(DigitalWorkstation.Core.Abstractions.Services.IApplicationLifetimeService),
            provider => provider.Resolve<ApplicationLifetimeService>());
        containerRegistry.RegisterSingleton<ICommandDispatcher, CommandDispatcher>();
        containerRegistry.RegisterSingleton<ShellContributionCollector>();
        containerRegistry.RegisterSingleton<WorkspaceNavigation>();
        containerRegistry.RegisterSingleton(typeof(DigitalWorkstation.Core.Abstractions.Services.IActivityContext),
            provider => provider.Resolve<WorkspaceNavigation>());
        containerRegistry.RegisterSingleton(typeof(DigitalWorkstation.Core.Abstractions.Services.IViewNavigationService),
            provider => provider.Resolve<WorkspaceNavigation>());

        // 框架声明仍归 Framework，稳定设置 Id 与资源来源保持不变。
        containerRegistry.RegisterSettings(typeof(FrameworkApplication).Assembly);
        var basicServices = Container.Resolve<BasicServices>();
        var moduleServices = Container.Resolve<ModuleServiceCatalog>();
        if (ApplicationLifetime is IControlledApplicationLifetime lifetime)
        {
            lifetime.Exit += (_, _) =>
            {
                _isShuttingDown = true;
                // 先逆序停止依赖基础服务的模块服务，再统一保存配置和释放计时器。
                try { moduleServices.Dispose(); }
                finally { basicServices.Dispose(); }
            };
        }

        try
        {
            basicServices.Start();
            var settings = Container.Resolve<ISettingsService>();
            ApplyLanguageSetting(settings);
            ApplicationFont.Apply(this, settings.Get<string>(GeneralSettings.FontSettingId));
            ApplicationPalette.Current.Start(this, settings.Get<string>(GeneralSettings.PaletteSettingId));
            Container.Resolve<IEventAggregator>().GetEvent<SettingChangedEvent>()
                .Subscribe(ApplyAppearanceChange, ThreadOption.UIThread);
        }
        catch
        {
            basicServices.Dispose();
            throw;
        }

        ResolveFrameworkServices();
    }

    private void ApplyAppearanceChange(SettingChanged change)
    {
        if (change is { SettingId: GeneralSettings.PaletteSettingId, NewValue: string choice })
            ApplicationPalette.Current.Apply(this, choice);
        if (change.SettingId == GeneralSettings.FontSettingId)
            ApplicationFont.Apply(this, change.NewValue as string);
    }
    
    private void ResolveFrameworkServices()
    {
        // 解析框架所需的服务
        _eventAggregator = Container.Resolve<IEventAggregator>();
        _windowManager = Container.Resolve<IMainWindowManager>();
    }

    /// <summary>
    ///     重写注册服务方法，注册框架所需的服务
    ///     注意：子类不需要重写此方法
    /// </summary>
    /// <param name="containerRegistry">
    ///     Prism 容器注册接口
    /// </param>
    protected override void RegisterTypes(IContainerRegistry containerRegistry)
    {
        RegisterFrameworkServices(containerRegistry);
        RegisterCustomService(containerRegistry);
    }

    /// <summary>
    ///     按已存语言设置应用 UI 区域性，下次启动由消费方读取生效。
    ///     必须先于一切模块 RegisterTypes——菜单/工具视图标题在注册扫描时经 ResourceText.Get 一次性解析；
    ///     未存值时回退声明默认值（zh-CN），与操作系统区域性无关
    /// </summary>
    private void ApplyLanguageSetting(ISettingsService settings)
    {
        var culture = settings.Get<UiLanguage>(GeneralSettings.LanguageSettingId).ToCultureInfo();
        CultureInfo.DefaultThreadCurrentCulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;
        CultureInfo.CurrentCulture = culture;
        CultureInfo.CurrentUICulture = culture;
        Name = SharedResources.ProductName;
    }

    /// <summary>
    ///     供子类重写以注册自定义服务
    /// </summary>
    /// <param name="containerRegistry">
    ///     Prism 容器注册接口
    /// </param>
    protected virtual void RegisterCustomService(IContainerRegistry containerRegistry)
    {
        // 供子类重写以注册自定义服务
    }

    // 工作区在扩展准备完毕后创建。
    protected override AvaloniaObject CreateShell() => null!;

    /// <summary>
    ///     自动化 ViewModel 定位器，在使用容器初始化 view 时，会自动将 ViewModel 与 View 关联
    ///     当前自动关联方案：
    ///     **/Views/*View.xaml -> **/ViewModels/*ViewModel.cs
    ///     **/Views/Windows/*Window.xaml -> **/ViewModels/Windows/*WindowViewModel.cs
    ///     **/Views/Pages/*Page.xaml -> **/ViewModels/Pages/*PageViewModel.cs
    ///     在 View.xaml 中 使用 mvvm:ViewModelLocator.AutoWireViewModel="True" 来启用自动关联
    /// </summary>
    protected override void ConfigureViewModelLocator()
    {
        base.ConfigureViewModelLocator();

        ViewModelLocationProvider.SetDefaultViewTypeToViewModelTypeResolver(viewType =>
        {
            var viewName = viewType.FullName;
            var viewAssembly = viewType.Assembly;

            if (string.IsNullOrEmpty(viewName))
            {
                return null;
            }

            var viewModelName = viewName.Replace("Views", "ViewModels");
            if (viewModelName.EndsWith("Window") || viewModelName.EndsWith("Page"))
            {
                viewModelName += "ViewModel";
            }

            if (viewModelName.EndsWith("View"))
            {
                viewModelName += "Model";
            }

            return viewAssembly.GetType(viewModelName);
        });

        // 也可以为特定 View 设置特定 ViewModel
        // ViewModelLocationProvider.Register<SpecialView, SpecialViewModel>();
    }
}
