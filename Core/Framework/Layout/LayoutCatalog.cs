using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using DigitalWorkstation.Core.Common;
using DigitalWorkstation.Core.Framework.Settings;

namespace DigitalWorkstation.Core.Framework.Layout;

public sealed record LayoutDescriptor(string Id, string FilePath, string EntryType);

/// <summary>只读程序集元数据。磁盘路径只来自安装目录，配置中的值仅用于匹配 Id。</summary>
public sealed class LayoutCatalog
{
    private LayoutCatalog(IReadOnlyList<LayoutDescriptor> layouts) => Layouts = layouts;
    public IReadOnlyList<LayoutDescriptor> Layouts { get; }

    public LayoutDescriptor? Select(string? id) =>
        Find(id) ?? Find(LayoutSetting.DefaultLayout) ?? Layouts.FirstOrDefault();

    private LayoutDescriptor? Find(string? id) =>
        Layouts.FirstOrDefault(layout => string.Equals(layout.Id, id, StringComparison.OrdinalIgnoreCase));

    public static LayoutCatalog Discover(string? directory = null)
    {
        var root = AppContext.BaseDirectory;
#if DEBUG
        directory ??= root;
#else
        directory ??= Path.Combine(root, "layouts");
#endif
        var candidates = Files(directory);
        if (candidates.Length == 0) return new LayoutCatalog([]);

        // 先用引用关系排除不可能实现布局的程序集，兼容跨程序集继承。
        var paths = candidates.Concat(Files(root)).Concat(Files(Path.Combine(root, "core")))
            .Concat(Files(Path.Combine(root, "modules")))
            .Concat(Files(Path.Combine(root, "libraries"), SearchOption.AllDirectories))
            .Where(p => !p.EndsWith(".resources.dll", StringComparison.OrdinalIgnoreCase))
            .Distinct(StringComparer.Ordinal).ToArray();
        var assemblies = new List<(string Path, string Name, string[] References)>();
        foreach (var path in paths)
        {
            try
            {
                using var stream = File.OpenRead(path);
                using var pe = new PEReader(stream);
                if (!pe.HasMetadata) continue;
                var reader = pe.GetMetadataReader();
                if (!reader.IsAssembly) continue;
                assemblies.Add((path, reader.GetString(reader.GetAssemblyDefinition().Name),
                    reader.AssemblyReferences.Select(r => reader.GetString(reader.GetAssemblyReference(r).Name)).ToArray()));
            }
            catch (Exception ex) when (IsScanError(ex)) { Warn(path, ex.Message); }
        }
        var reachable = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { typeof(IMainWindowLayout).Assembly.GetName().Name! };
        int count;
        do
        {
            count = reachable.Count;
            foreach (var a in assemblies)
                if (!reachable.Contains(a.Name) && a.References.Any(reachable.Contains)) reachable.Add(a.Name);
        } while (reachable.Count != count);

        var runtime = Files(Path.GetDirectoryName(typeof(object).Assembly.Location)!);
        var resolver = new PathAssemblyResolver(runtime.Concat(assemblies.Select(a => a.Path)).Distinct(StringComparer.Ordinal));
        using var context = new MetadataLoadContext(resolver, typeof(object).Assembly.GetName().Name);
        var contractType = typeof(IMainWindowLayout);
        var contract = context.LoadFromAssemblyPath(contractType.Assembly.Location).GetType(contractType.FullName!, true)!;
        var found = new List<LayoutDescriptor>();
        var inDirectory = candidates.ToHashSet(StringComparer.Ordinal);
        var possible = assemblies.Where(a => inDirectory.Contains(a.Path) && reachable.Contains(a.Name))
            .GroupBy(a => a.Name, StringComparer.OrdinalIgnoreCase);
        foreach (var group in possible)
        {
            // 同标识不同编译版本也必须同时排除，不能由元数据上下文先加载的版本胜出。
            if (group.Count() != 1)
            {
                Warn(group.Key, $"重复程序集：{string.Join(", ", group.Select(a => a.Path))}");
                continue;
            }
            var a = group.First();
            try
            {
                var assembly = context.LoadFromAssemblyPath(a.Path);
                var entries = assembly.GetTypes().Where(t => t.IsVisible && t.IsClass && !t.IsAbstract &&
                    !t.ContainsGenericParameters && contract.IsAssignableFrom(t)).ToArray();
                if (entries.Length == 0) continue;
                if (entries.Length != 1 || entries[0].GetConstructor(Type.EmptyTypes) is null)
                {
                    Warn(a.Path, "需要唯一公开的布局入口和公共无参构造函数");
                    continue;
                }
                const string prefix = "DigitalWorkstation.";
                var id = a.Name.StartsWith(prefix, StringComparison.Ordinal) ? a.Name[prefix.Length..] : a.Name;
                found.Add(new LayoutDescriptor(id, a.Path, entries[0].FullName!));
            }
            catch (Exception ex) when (IsScanError(ex)) { Warn(a.Path, ex.Message); }
        }
        var unique = new List<LayoutDescriptor>();
        foreach (var group in found.GroupBy(l => l.Id, StringComparer.OrdinalIgnoreCase).OrderBy(g => g.Key, StringComparer.Ordinal))
        {
            if (group.Count() == 1) unique.Add(group.First());
            else Warn(group.Key, $"重复布局标识：{string.Join(", ", group.Select(l => l.FilePath))}");
        }
        return new LayoutCatalog(unique);
    }

    private static string[] Files(string directory, SearchOption depth = SearchOption.TopDirectoryOnly)
    {
        try
        {
            return Directory.Exists(directory) ? Directory.GetFiles(directory, "*.dll", new EnumerationOptions
            {
                RecurseSubdirectories = depth == SearchOption.AllDirectories,
                IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint
            }) : [];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Warn(directory, ex.Message); return []; }
    }
    private static bool IsScanError(Exception ex) => ex is BadImageFormatException or IOException or
        UnauthorizedAccessException or TypeLoadException or ReflectionTypeLoadException or NotSupportedException;
    private static void Warn(string path, string reason) => Logger.Warning($"Skipping layout {path}: {reason}", nameof(LayoutCatalog));
}
