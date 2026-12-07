namespace DigitalWorkstation.Core.Abstractions.Settings;

public static class UserConfigurationPaths
{
    private static readonly string DirectoryPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Digital.Workstation");

    public static string SettingsFile { get; } = Path.Combine(DirectoryPath, "settings.json");
    public static string PaletteFile { get; } = Path.Combine(DirectoryPath, "palettes.json");
}
