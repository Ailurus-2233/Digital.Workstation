using Avalonia.Controls;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Styling;
using DigitalWorkstation.Core.Framework.Windows;

namespace DigitalWorkstation.DashBoard.Views.Windows;

public partial class DashBoardWindow : Window, IStartupWindowTransition
{
    private static readonly TimeSpan ReadyHold = TimeSpan.FromMilliseconds(650);
    private static readonly TimeSpan FadeDuration = TimeSpan.FromMilliseconds(240);
    private readonly CancellationTokenSource _closed = new();
    private Task _fadeIn = Task.CompletedTask;

    public DashBoardWindow()
    {
        InitializeComponent();
    }

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        _fadeIn = FadeAsync(0, 1, _closed.Token);
    }

    public async Task FinishAsync()
    {
        var token = _closed.Token;
        try
        {
            await _fadeIn;
            await Task.Delay(ReadyHold, token);
            await FadeAsync(1, 0, token);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            // 用户关闭启动窗口时，直接将控制权交还启动流程。
        }
    }

    private Task FadeAsync(double from, double to, CancellationToken token)
    {
        // 动画移除后沿用目标透明度，避免切换主窗口前闪回一帧。
        LoadingSurface.Opacity = to;
        var animation = new Animation
        {
            Duration = FadeDuration,
            FillMode = FillMode.Both,
            Easing = new SineEaseInOut(),
            Children =
            {
                new KeyFrame { Cue = new Cue(0), Setters = { new Setter(OpacityProperty, from) } },
                new KeyFrame { Cue = new Cue(1), Setters = { new Setter(OpacityProperty, to) } }
            }
        };
        return animation.RunAsync(LoadingSurface, token);
    }

    protected override void OnClosed(EventArgs e)
    {
        _closed.Cancel();
        base.OnClosed(e);
    }
}
