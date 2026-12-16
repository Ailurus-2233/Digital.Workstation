using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DigitalWorkstation.Core.Common.Events;
using DigitalWorkstation.Host.Resources;

namespace DigitalWorkstation.Host.ViewModels.Windows;

/// <summary>
///     启动台进度窗 ViewModel：订阅启动进度与模块失败事件，显示阶段名、当前模块名与 i/N；
///     模块失败时显示错误详情，"继续/退出"按钮把决策发布回启动序列
/// </summary>
public partial class StartupWindowViewModel : ObservableObject
{
    private readonly IEventAggregator _eventAggregator;

    public StartupWindowViewModel(IEventAggregator eventAggregator)
    {
        _eventAggregator = eventAggregator;
        eventAggregator.GetEvent<StartupProgressEvent>().Subscribe(OnProgress, ThreadOption.UIThread, true);
        eventAggregator.GetEvent<ModuleLoadFailedEvent>().Subscribe(OnModuleFailed, ThreadOption.UIThread, true);
    }

    [ObservableProperty]
    private string _phaseText = HostResources.SplashStartingText;

    [ObservableProperty]
    private string _moduleText = string.Empty;

    [ObservableProperty]
    private string _counterText = string.Empty;

    [ObservableProperty]
    private bool _isIndeterminate = true;

    [ObservableProperty]
    private double _processedPercent;

    [ObservableProperty]
    private bool _isFailed;

    [ObservableProperty]
    private string _errorMessage = string.Empty;

    private void OnProgress(StartupProgress progress)
    {
        IsFailed = false;
        PhaseText = progress.Phase switch
        {
            StartupPhase.CoreServices => HostResources.SplashPhaseCoreServices,
            StartupPhase.LoadingModules => HostResources.SplashPhaseLoadingModules,
            StartupPhase.Ready => HostResources.SplashPhaseReady,
            _ => PhaseText
        };
        UpdateProgress(progress);
    }

    [ObservableProperty]
    private bool _canContinue = true;

    private void OnModuleFailed(ModuleLoadFailure failure)
    {
        CanContinue = failure.CanContinue;
        IsFailed = true;
        PhaseText = HostResources.SplashPhaseFailed;
        UpdateProgress(new StartupProgress(StartupPhase.LoadingModules, failure.ModuleName, failure.ModuleIndex, failure.ModuleCount));
        ErrorMessage = failure.ErrorMessage;
    }

    private void UpdateProgress(StartupProgress progress)
    {
        ModuleText = progress.ModuleName ?? string.Empty;
        CounterText = progress.ModuleCount > 0 ? $"{progress.ModuleIndex} / {progress.ModuleCount}" : string.Empty;
        IsIndeterminate = progress.Phase == StartupPhase.CoreServices;
        // 加载事件在模块开始时发布，进度条只计入此前已处理的项。
        ProcessedPercent = progress.Phase switch
        {
            StartupPhase.Ready => 100,
            StartupPhase.LoadingModules when progress.ModuleCount > 0 =>
                100.0 * (progress.ModuleIndex - 1) / progress.ModuleCount,
            _ => 0
        };
    }

    /// <summary>
    ///     继续：跳过失败模块，加载其余模块并进入工作区
    /// </summary>
    [RelayCommand]
    private void Continue()
    {
        _eventAggregator.GetEvent<StartupFailureActionEvent>().Publish(StartupFailureAction.Continue);
    }

    /// <summary>
    ///     退出：终止应用
    /// </summary>
    [RelayCommand]
    private void Exit()
    {
        _eventAggregator.GetEvent<StartupFailureActionEvent>().Publish(StartupFailureAction.Exit);
    }
}
