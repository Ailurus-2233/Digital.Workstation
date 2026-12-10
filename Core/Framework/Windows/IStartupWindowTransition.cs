namespace DigitalWorkstation.Core.Framework.Windows;

public interface IStartupWindowTransition
{
    /// <summary>就绪后展示完成状态，等待启动窗口的离场动画结束。</summary>
    Task FinishAsync();
}
