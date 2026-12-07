using System.Text.Json;
using DigitalWorkstation.Core.Common;

namespace DigitalWorkstation.Core.Framework.Settings;

public static class LayoutSetting
{
    public const string Id = "launcher.layout";
    public const string DefaultLayout = "Workstation";

    // 必须在创建 Application（以及它的 Prism 容器）前选定宿主。只读设置服务保存的这一项。
    public static string ReadForStartup(string settingsPath)
    {
        try
        {
            if (!File.Exists(settingsPath)) return DefaultLayout;
            using var document = JsonDocument.Parse(File.ReadAllText(settingsPath));
            if (!document.RootElement.TryGetProperty(Id, out var value)) return DefaultLayout;
            return value.ValueKind == JsonValueKind.String && value.GetString() is { Length: > 0 } id ? id : DefaultLayout;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException)
        {
            Logger.Warning($"Cannot read {Id} ({ex.GetType().Name}), using {DefaultLayout}.", nameof(LayoutSetting));
            return DefaultLayout;
        }
    }
}
