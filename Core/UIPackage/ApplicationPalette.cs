using System.Globalization;
using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media;
using Avalonia.Styling;
using DigitalWorkstation.Core.Abstractions.Settings;

namespace DigitalWorkstation.Core.UIPackage;

public sealed class ApplicationPalette
{
    public const string DefaultId = "Peacock";
    private static readonly Lazy<ApplicationPalette> Installed = new(() =>
        LoadUserFile(UserConfigurationPaths.PaletteFile, Path.Combine(AppContext.BaseDirectory, "palettes.json")));
    public static ApplicationPalette Current => Installed.Value;

    // 同一角色供两个布局共用，JSON 可为单个资源指定例外。
    private static readonly Dictionary<string, string[]> Roles = new()
    {
        ["canvas"] = ["SemiColorBackground0", "ChromeStatusBarForeground"],
        ["rail"] = ["SemiColorBackground1"],
        ["nav"] = ["SemiColorNavBackground"],
        ["card"] = ["SemiColorBackground2", "MenuFlyoutBackground", "ToolBoxCard"],
        ["line"] = ["SemiColorBorder", "MenuFlyoutBorderBrush", "ToolBoxCardBorder"],
        ["ink"] = ["SemiColorText0", "CaptionButtonForeground"],
        ["muted"] = ["SemiColorText1", "SemiColorText2", "ToolBoxMuted"],
        ["hover"] = ["SemiColorFill1", "ToolBoxHover"],
        ["active"] = ["SemiColorFill2", "ToolBoxActive"],
        ["accent"] = ["ChromeStatusBarBackground", "ChromeActivityBarItemActiveForeground", "ChromeSashHoverBrush",
            "ToolBoxAccent", "ToolBoxIcon", "ToolBoxHoverBorder"],
        ["secondary"] = ["ToolBoxSecondaryIcon"]
    };

    public sealed record Palette(string Id, string Name, string? NameEn, ThemeVariant Variant,
        IReadOnlyDictionary<string, Color> Colors)
    {
        public string DisplayName => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "en" ? NameEn ?? Name : Name;

        internal void ApplyTo(IResourceDictionary resources)
        {
            foreach (var (key, color) in Colors) resources[key] = new SolidColorBrush(color);
            resources["MenuItemPadding"] = new Thickness(16, 1.5);
            resources["MenuFlyoutFontSize"] = 12.0;
        }
    }

    private ApplicationPalette(List<Palette> choices) => Choices = choices.AsReadOnly();
    public IReadOnlyList<Palette> Choices { get; private set; }
    public event Action? Reloaded;
    private string? _activeId;

    public Palette Resolve(string? id) => Find(id) ?? Find(DefaultId) ?? Choices[0];
    private Palette? Find(string? id) => Choices.FirstOrDefault(p => string.Equals(p.Id, id, StringComparison.OrdinalIgnoreCase));

    public void Apply(Application app, string? id)
    {
        _activeId = id;
        var palette = Resolve(id);
        app.RequestedThemeVariant = palette.Variant;
        palette.ApplyTo(app.Resources);
    }

    public void Start(Application app, string? id)
    {
        Apply(app, id);
        if (app.ApplicationLifetime is not IControlledApplicationLifetime lifetime) return;
        try
        {
            var watcher = new PaletteFileWatcher(UserConfigurationPaths.PaletteFile, this, app);
            lifetime.Exit += (_, _) => watcher.Dispose();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            Console.Error.WriteLine($"Cannot watch {UserConfigurationPaths.PaletteFile}: {ex.Message}");
        }
    }

    internal bool TryReload(string path, Application app)
    {
        try
        {
            using var input = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            // 编辑器可能分多次写入；完整解析成功之后才替换当前配色。
            Choices = Read(input, path, Console.Error.WriteLine, strict: true).Choices;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            Console.Error.WriteLine($"Keeping current palettes: {path}: {ex.Message}");
            return false;
        }
        Apply(app, _activeId);
        Reloaded?.Invoke();
        return true;
    }

    public static ApplicationPalette LoadUserFile(string path, string legacyPath, Action<string>? warn = null)
    {
        warn ??= Console.Error.WriteLine;
        if (!File.Exists(path))
        {
            try
            {
                var directory = Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
                var temp = Path.Combine(directory.FullName, Path.GetRandomFileName());
                using var source = File.Exists(legacyPath) ? File.OpenRead(legacyPath) : OpenDefaults();
                var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                try
                {
                    using (output) source.CopyTo(output);
                    File.Move(temp, path);
                }
                finally { File.Delete(temp); }
            }
            catch (IOException) when (File.Exists(path)) { /* 另一个实例已完成初始化。 */ }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                warn($"Cannot initialize {path}: {ex.Message}");
            }
        }
        return Load(path, warn);
    }

    private static Stream OpenDefaults() =>
        typeof(ApplicationPalette).Assembly.GetManifestResourceStream("palettes.json")!;

    public static ApplicationPalette Load(string path, Action<string>? warn = null)
    {
        warn ??= Console.Error.WriteLine;
        try
        {
            using var input = File.OpenRead(path);
            return Read(input, path, warn);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            warn($"Cannot load {path}: {ex.Message} Using bundled palettes.");
        }

        using var defaults = OpenDefaults();
        return Read(defaults, "embedded palettes.json", warn);
    }

    private static ApplicationPalette Read(Stream input, string source, Action<string> warn, bool strict = false)
    {
        using var document = JsonDocument.Parse(input);
        if (document.RootElement.ValueKind != JsonValueKind.Array) throw new JsonException("Expected an array.");
        var choices = new List<Palette>();
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int index = 0;
        foreach (var entry in document.RootElement.EnumerateArray())
        {
            try
            {
                var palette = Parse(entry);
                if (!ids.Add(palette.Id)) throw new JsonException($"Duplicate id '{palette.Id}'.");
                choices.Add(palette);
            }
            catch (JsonException ex) when (!strict) { warn($"{source}[{index}]: {ex.Message}"); }
            index++;
        }
        return choices.Count > 0 ? new(choices) : throw new JsonException("No valid palettes.");
    }

    private static Palette Parse(JsonElement item)
    {
        static string Text(JsonElement obj, string key) =>
            obj.ValueKind == JsonValueKind.Object && obj.TryGetProperty(key, out var value) &&
            value.ValueKind == JsonValueKind.String && value.GetString()?.Trim() is { Length: > 0 } text
                ? text : throw new JsonException($"Expected non-empty string '{key}'.");

        static Color Hex(string text, string key) =>
            text.Length == 7 && text[0] == '#' && text.AsSpan(1).IndexOfAnyExcept("0123456789abcdefABCDEF") < 0
                ? Color.Parse(text) : throw new JsonException($"Expected #RRGGBB for '{key}'.");

        var id = Text(item, "id");
        var name = Text(item, "name");
        var nameEn = item.TryGetProperty("nameEn", out _) ? Text(item, "nameEn") : null;
        var variant = Text(item, "variant") switch
        {
            "Light" => ThemeVariant.Light,
            "Dark" => ThemeVariant.Dark,
            _ => throw new JsonException("Expected 'Light' or 'Dark' for 'variant'.")
        };
        if (!item.TryGetProperty("colors", out var colors)) throw new JsonException("Missing 'colors'.");
        var resources = new Dictionary<string, Color>();
        foreach (var (role, keys) in Roles)
        {
            var color = Hex(Text(colors, role), role);
            foreach (var key in keys) resources.Add(key, color);
        }
        if (item.TryGetProperty("overrides", out var overrides))
        {
            if (overrides.ValueKind != JsonValueKind.Object) throw new JsonException("Expected object 'overrides'.");
            foreach (var key in overrides.EnumerateObject())
            {
                if (!resources.ContainsKey(key.Name)) throw new JsonException($"Unknown resource '{key.Name}'.");
                resources[key.Name] = Hex(Text(overrides, key.Name), key.Name);
            }
        }
        return new(id, name, nameEn, variant, resources);
    }
}
