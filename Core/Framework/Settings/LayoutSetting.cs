using System.Text.Json;
using DigitalWorkstation.Core.Common;

namespace DigitalWorkstation.Core.Framework.Settings;

public static class LayoutSetting
{
    public const string Id = "launcher.layout";
    public const string DefaultLayout = "Workstation";

    // 必须在创建 Application（以及它的 Prism 容器）前选定宿主。只读设置服务保存的这一项。
    public static string ReadForStartup(string settingsPath) => ReadString(settingsPath, Id) ?? DefaultLayout;

    internal static string? ReadString(string settingsPath, string key)
    {
        try
        {
            if (!File.Exists(settingsPath)) return null;
            using var document = JsonDocument.Parse(File.ReadAllText(settingsPath));
            if (!document.RootElement.TryGetProperty(key, out var value)) return null;
            return value.ValueKind == JsonValueKind.String && value.GetString() is { Length: > 0 } id ? id : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException)
        {
            Logger.Warning($"Cannot read {key} ({ex.GetType().Name}), using its default.", nameof(LayoutSetting));
            return null;
        }
    }
}
