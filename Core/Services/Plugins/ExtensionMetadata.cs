using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

namespace DigitalWorkstation.Core.Services.Plugins;

/// <summary>只读 PE，不将待检查的程序集载入运行上下文。</summary>
public sealed record ExtensionMetadata(string AssemblyName, string? Id, string? Version, string? Required)
{
    public static ExtensionMetadata Read(string path)
    {
        using var stream = File.OpenRead(path);
        using var pe = new PEReader(stream);
        var reader = pe.GetMetadataReader();
        var definition = reader.GetAssemblyDefinition();
        var values = new Dictionary<string,string?>();
        foreach (var handle in definition.GetCustomAttributes())
        {
            var attribute = reader.GetCustomAttribute(handle);
            if (attribute.Constructor.Kind != HandleKind.MemberReference) continue;
            var member = reader.GetMemberReference((MemberReferenceHandle)attribute.Constructor);
            if (member.Parent.Kind != HandleKind.TypeReference) continue;
            var type = reader.GetTypeReference((TypeReferenceHandle)member.Parent);
            if (reader.GetString(type.Namespace) != "System.Reflection" ||
                reader.GetString(type.Name) != "AssemblyMetadataAttribute") continue;
            var blob = reader.GetBlobReader(attribute.Value);
            if (blob.ReadUInt16() != 1) throw new InvalidDataException(path);
            var key = blob.ReadSerializedString();
            if (key is "ExtensionId" or "WorkstationVersion" or "RequiredContractVersion")
                if (!values.TryAdd(key, blob.ReadSerializedString())) throw new InvalidDataException(key);
        }
        return new(reader.GetString(definition.Name), values.GetValueOrDefault("ExtensionId"),
            values.GetValueOrDefault("WorkstationVersion"), values.GetValueOrDefault("RequiredContractVersion"));
    }

    public bool Supports(System.Version host) =>
        System.Version.TryParse(Required, out var required) && required.Build == -1 &&
        required.Major == host.Major && required.Minor <= host.Minor &&
        System.Version.TryParse(Version, out var release) && release.Build >= 0 && release.Revision == -1;
}
