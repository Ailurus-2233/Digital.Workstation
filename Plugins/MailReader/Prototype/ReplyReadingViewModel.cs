using CommunityToolkit.Mvvm.ComponentModel;

namespace DigitalWorkstation.MailReader.Prototype;

public sealed partial class ReplyReadingViewModel : ObservableObject
{
    [ObservableProperty, NotifyPropertyChangedFor(nameof(IsIndexed))]
    private int mode;
    [ObservableProperty] private int selectedIndex;
    [ObservableProperty] private string[] titles = [];
    public bool IsIndexed => Mode == 1;

    internal void SetSections(IReadOnlyList<ReplySections.Section> sections)
    {
        Titles = sections.Select((section, i) => $"{i + 1:00}   {section.Title}").ToArray();
        SelectedIndex = sections.Count == 0 ? -1 : 0;
    }
}
