using Avalonia;
using Avalonia.Media;

namespace DigitalWorkstation.Core.UIPackage;

public static class ApplicationFont
{
    // 空值表示跟随系统，配置中只保存明确选择的字体家族名。
    public const string SystemDefault = "";

    private static FontFamily? FindInstalled(string? name) =>
        string.IsNullOrWhiteSpace(name) ? null : FontManager.Current.SystemFonts.FirstOrDefault(
            family => string.Equals(family.Name, name, StringComparison.OrdinalIgnoreCase));

    public static void Apply(Application app, string? name)
    {
        var family = FindInstalled(name) ?? FontManager.Current.DefaultFontFamily;
        // Avalonia 和 Semi 模板分别引用这些资源，动态资源会一并更新已打开的窗口与弹层。
        app.Resources["DefaultFontFamily"] = family;
        app.Resources["SemiFontFamilyRegular"] = family;
        app.Resources["CodeFontFamily"] = family;
    }
}
