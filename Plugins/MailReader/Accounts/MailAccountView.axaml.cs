using Avalonia.Controls;
using Avalonia.VisualTree;
using DigitalWorkstation.Core.Abstractions.Settings;

namespace DigitalWorkstation.MailReader.Accounts;

public partial class MailAccountView : UserControl
{
    public MailAccountView() => InitializeComponent();

    internal MailAccountView(MailAccountViewModel editor) : this()
    {
        // The host supplies the settings draft as the panel's inherited DataContext.
        Form.DataContext = editor;
        AttachedToVisualTree += (_, _) => editor.SetDraft(DataContext as ISettingGroupDraft);
        DataContextChanged += (_, _) =>
        {
            if (this.IsAttachedToVisualTree()) editor.SetDraft(DataContext as ISettingGroupDraft);
        };
        DetachedFromVisualTree += (_, _) => editor.SetDraft(null);
    }
}
