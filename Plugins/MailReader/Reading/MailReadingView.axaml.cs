using DigitalWorkstation.MailReader.Inbox;
using Avalonia.Controls;

namespace DigitalWorkstation.MailReader.Reading;

public partial class MailReadingView : UserControl
{
    public MailReadingView() : this(new MailReadingViewModel()) { }

    internal MailReadingView(MailReadingViewModel reader)
    {
        InitializeComponent();
        Page.DataContext = reader;
        AttachedToVisualTree += (_, _) => reader.Activate();
        DetachedFromVisualTree += (_, _) => reader.Deactivate();
        DataContextChanged += (_, _) =>
        {
            reader.SetDocument(DataContext as MailMessage);
            Recipients.IsChecked = false;
            CcRecipients.IsChecked = false;
            Page.ScrollToHome();
        };
    }
}
