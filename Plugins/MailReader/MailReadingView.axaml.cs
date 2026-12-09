using Avalonia.Controls;

namespace DigitalWorkstation.MailReader;

public partial class MailReadingView : UserControl
{
    internal MailService? AttachmentSource { get; }
    public MailReadingView(MailService service) : this() => AttachmentSource = service;
    public MailReadingView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) =>
        {
            Recipients.IsChecked = false;
            CcRecipients.IsChecked = false;
            Page.ScrollToHome();
        };
    }
}
