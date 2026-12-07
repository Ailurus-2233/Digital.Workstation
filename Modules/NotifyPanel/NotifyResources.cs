using Avalonia.Data.Converters;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using DigitalWorkstation.Core.Abstractions.Notifications;
using DigitalWorkstation.Core.Resource;

namespace DigitalWorkstation.NotifyPanel;

public static class NotifyResources
{
    private static string Get(string key) => ResourceText.Get(typeof(NotifyResources), key);

    public static string Title => Get(nameof(Title));
    public static string Empty => Get(nameof(Empty));
    public static string Remove => Get(nameof(Remove));
    public static string Dismiss => Get(nameof(Dismiss));
    public static FuncValueConverter<NotifyLevel, string> LevelLabel { get; } = new(level => Get(level.ToString()));
    public static FuncValueConverter<NotifyLevel, IBrush> LevelAccent { get; } = new(level => Palette(level).Accent);
    public static FuncValueConverter<NotifyLevel, IBrush> LevelBackground { get; } = new(level => Palette(level).Background);

    private static readonly ImmutableSolidColorBrush InfoBackground = new(0xFF192A3B);
    private static readonly ImmutableSolidColorBrush SuccessBackground = new(0xFF192E25);
    private static readonly ImmutableSolidColorBrush WarningBackground = new(0xFF342C1B);
    private static readonly ImmutableSolidColorBrush ErrorBackground = new(0xFF392323);

    private static (IBrush Accent, IBrush Background) Palette(NotifyLevel level) => level switch
    {
        NotifyLevel.Success => (Brushes.MediumSeaGreen, SuccessBackground),
        NotifyLevel.Warning => (Brushes.Goldenrod, WarningBackground),
        NotifyLevel.Error => (Brushes.Salmon, ErrorBackground),
        _ => (Brushes.CornflowerBlue, InfoBackground)
    };
}
