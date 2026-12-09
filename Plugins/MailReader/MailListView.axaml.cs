using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using DigitalWorkstation.Core.Abstractions.Contributions;
using DigitalWorkstation.MailReader.Resources;

namespace DigitalWorkstation.MailReader;

[ToolView("mail-reader.inbox", typeof(MailResources), nameof(MailResources.PluginName),
    Default = ToolViewPlacement.ActivityBar, Order = 10,
    Icon = "M2 4h20v16H2V4m2 2v1l8 5 8-5V6l-8 5-8-5m0 3v9h16V9l-8 5-8-5")]
public partial class MailListView : UserControl
{
    public MailListView() : this(DigitalWorkstation.Core.Common.IoC.Provider.Resolve<MailService>()) { }

    public MailListView(MailService service)
    {
        InitializeComponent();
        DataContext = service;
    }

    private void OnMessageTapped(object? sender, TappedEventArgs e)
    {
        if (sender is Control { DataContext: MailThread node } control)
            Activate(node, control.FindAncestorOfType<TreeViewItem>());
    }

    private void OnMessageKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && sender is TreeView { SelectedItem: MailThread node })
        {
            Activate(node, (e.Source as Control)?.FindAncestorOfType<TreeViewItem>(includeSelf: true));
            e.Handled = true;
        }
    }
    private void Activate(MailThread node, TreeViewItem? item)
    {
        if (node.IsGroup)
        {
            if (item != null) item.SetCurrentValue(TreeViewItem.IsExpandedProperty, !item.IsExpanded);
        }
        else if (DataContext is MailService service) service.OpenMessageCommand.Execute(node.Message);
    }
}
