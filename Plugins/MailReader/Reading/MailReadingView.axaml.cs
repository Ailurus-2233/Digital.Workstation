using DigitalWorkstation.Core.Abstractions.Services;
using DigitalWorkstation.MailReader.Inbox;
using Avalonia.Controls;

namespace DigitalWorkstation.MailReader.Reading;

public partial class MailReadingView : UserControl
{
    public MailReadingView() : this(new MailReadingViewModel()) { }

    internal MailReadingView(MailReadingViewModel reader)
    {
        InitializeComponent();
        DataContext = Page.DataContext = reader;
        AttachedToVisualTree += (_, _) => reader.Activate();
        DetachedFromVisualTree += (_, _) => reader.Deactivate();
        reader.DocumentOpened += () =>
        {
            Recipients.IsChecked = false;
            CcRecipients.IsChecked = false;
            Page.ScrollToHome();
        };
    }
}
