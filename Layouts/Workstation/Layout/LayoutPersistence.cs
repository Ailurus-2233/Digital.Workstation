using DigitalWorkstation.Workstation;
using System.Text.Json;
using System.Text.Json.Serialization;
using DigitalWorkstation.Core.Common;
using DigitalWorkstation.Core.Services.Persistence;

namespace DigitalWorkstation.Core.Services.Layout;

/// <summary>
///     布局持久化服务：%AppData%/Digital.Workstation/layouts/Workstation/layout.json 的读/写/删。
///     读容错：文件缺失/损坏/版本不识别 → 返回 null，调用方静默按默认布局启动；
///     写防抖：500ms 内的连续布局变更合并为最后一次落盘。文件读写失败只记日志不打断应用
/// </summary>
public sealed class LayoutPersistence
{
    /// <summary>
    ///     布局配置文件路径
    /// </summary>
    public string FilePath { get; }

    public LayoutPersistence(ConfigurationPersistence persistence) : this(persistence, Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "Digital.Workstation", "layouts", "Workstation", "layout.json")) { }

    internal LayoutPersistence(ConfigurationPersistence persistence, string path)
    {
        FilePath = path;
        _file = persistence.CreateFile<ShellLayoutDto>(path, SerializerOptions);
    }

    private bool _readOnly;
    private Dictionary<string, ToolViewPlacementEntry> _saved = [];

    private void Migrate()
    {
        var folder = Path.GetDirectoryName(FilePath)!;
        var legacy = Path.GetFullPath(Path.Combine(folder, "..", "..", "layout.json"));
        if (File.Exists(FilePath) || !File.Exists(legacy) || File.Exists(legacy + ".bak")) return;
        var previous = JsonSerializer.Deserialize<ShellLayoutDto>(File.ReadAllText(legacy), SerializerOptions);
        if (previous?.Version != ShellLayoutDto.CurrentVersion) return;
        Directory.CreateDirectory(folder);
        File.Copy(legacy, legacy + ".bak");
        File.Copy(legacy, FilePath);
    }

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly DebouncedJsonFile<ShellLayoutDto> _file;

    /// <summary>
    ///     读取持久化布局；文件缺失返回 null（首次启动常态），损坏/版本不识别记 Warning 后返回 null
    /// </summary>
    public ShellLayoutDto? Load()
    {
        try
        {
            Migrate();
            if (!File.Exists(FilePath))
            {
                return null;
            }

            var raw = File.ReadAllText(FilePath);
            using var json = JsonDocument.Parse(raw);
            if (json.RootElement.TryGetProperty("version", out var version) &&
                version.TryGetInt32(out var number) && number > ShellLayoutDto.CurrentVersion)
            {
                _readOnly = true;
                return null;
            }
            var layout = JsonSerializer.Deserialize<ShellLayoutDto>(raw, SerializerOptions);
            if (layout is null)
            {
                Logger.Warning($"Layout configuration is empty; using the default layout: {FilePath}",
                    nameof(LayoutPersistence));
                return null;
            }

            if (layout.Version != ShellLayoutDto.CurrentVersion)
            {
                _readOnly = layout.Version > ShellLayoutDto.CurrentVersion;
                Logger.Warning($"Unrecognized layout configuration version {layout.Version} (current version: {ShellLayoutDto.CurrentVersion}); using the default layout: {FilePath}",
                    nameof(LayoutPersistence));
                return null;
            }

            _saved = layout.Placements ?? [];
            return layout with { Placements = _saved };
        }
        catch (Exception exception)
        {
            Logger.Warning($"Failed to read layout configuration ({exception.GetType().Name}); using the default layout: {FilePath}",
                nameof(LayoutPersistence));
            return null;
        }
    }

    /// <summary>
    ///     调度一次防抖保存：500ms 内的连续调用只落盘最后一份布局
    /// </summary>
    public void ScheduleSave(ShellLayoutDto layout)
    {
        if (_readOnly) return;
        var merged = new Dictionary<string, ToolViewPlacementEntry>(_saved);
        foreach (var pair in layout.Placements) merged[pair.Key] = pair.Value;
        _file.ScheduleSave(layout with { Placements = merged });
    }

    /// <summary>
    ///     等待在途写入，作废未落盘的防抖快照，再删除配置文件，避免旧回调重新创建文件。
    /// </summary>
    public void Delete()
    {
        if (_readOnly) return;
        _saved = [];
        _file.Delete();
    }
}
