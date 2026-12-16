using Avalonia.Controls;
using Avalonia.Input;
using DigitalWorkstation.Core.Abstractions.Contributions;
using DigitalWorkstation.MailReader.Resources;

namespace DigitalWorkstation.MailReader.Inbox;

[ToolView("mail-reader.inbox", typeof(MailResources), nameof(MailResources.PluginName),
    Description = "浏览收件箱，在列表旁阅读邮件正文", Keywords = "邮件 邮箱 收信 email inbox",
    Order = 10,
    Icon = "M2 4h20v16H2V4m2 2v1l8 5 8-5V6l-8 5-8-5m0 3v9h16V9l-8 5-8-5")]
public partial class MailListView : UserControl
{
    public MailListView()
    {
        InitializeComponent();
        AttachedToVisualTree += (_, _) => (DataContext as MailListViewModel)?.Activate();
        DetachedFromVisualTree += (_, _) => (DataContext as MailListViewModel)?.Deactivate();
    }

    private void OnMessageTapped(object? sender, TappedEventArgs e)
    {
        if (sender is Control { DataContext: MailThread node } && DataContext is MailListViewModel vm)
            vm.ActivateThreadCommand.Execute(node);
    }

    private void OnMessageKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && sender is TreeView { SelectedItem: MailThread node } && DataContext is MailListViewModel vm)
        {
            vm.ActivateThreadCommand.Execute(node);
            e.Handled = true;
        }
    }
}
