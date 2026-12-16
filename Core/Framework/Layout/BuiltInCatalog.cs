using System.Reflection;
using DigitalWorkstation.Core.Services.Plugins;

namespace DigitalWorkstation.Core.Framework.Layout;

public sealed record BuiltInEntry(string Id, string AssemblyName, string Name, bool IsLayout);

public sealed class BuiltInCatalog(Assembly host)
{
    public string Version { get; } = Value(host, "WorkstationVersion");
    public Version Contract { get; } = System.Version.Parse(Value(host, "WorkstationContractVersion"));
    public IReadOnlyList<BuiltInEntry> Entries { get; } = Read(host);

    private static string Value(Assembly assembly, string key) =>
        assembly.GetCustomAttributes<AssemblyMetadataAttribute>().Single(a => a.Key == key).Value!;

    private static List<BuiltInEntry> Read(Assembly host)
    {
        using var stream = new StreamReader(host.GetManifestResourceStream("builtins.txt")!);
        List<BuiltInEntry> entries = [];
        while (stream.ReadLine() is { } line)
        {
            var fields = line.Split('|');
            entries.Add(new(fields[0], fields[1], fields[2], bool.Parse(fields[3])));
        }
        return entries;
    }

    public void ValidateProduct(string root)
    {
        var launcher = Path.Combine(root, "DigitalWorkstation.dll");
        foreach (var path in Directory.EnumerateFiles(Path.Combine(root, "core"), "DigitalWorkstation.Core.*.dll")
                     .Prepend(launcher))
        {
            var metadata = ExtensionMetadata.Read(path);
            if (metadata.Version != Version)
                throw new InvalidDataException($"{metadata.AssemblyName} 版本 {metadata.Version} 与 Host {Version} 不一致。");
        }
    }

    public bool Accepts(string id, string path, bool layout)
    {
        var info = ExtensionMetadata.Read(path);
        var matches = Entries.Where(e => e.Id.Equals(id, StringComparison.OrdinalIgnoreCase) ||
            e.AssemblyName.Equals(info.AssemblyName, StringComparison.OrdinalIgnoreCase)).ToArray();
        if (matches.Length == 0) return layout && info.Id == id && info.Supports(Contract);
        return matches.Length == 1 && matches[0].IsLayout == layout &&
            matches[0].Id == id && matches[0].AssemblyName == info.AssemblyName &&
            info.Id == id && info.Version == Version;
    }
}
