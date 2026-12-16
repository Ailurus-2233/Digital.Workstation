using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Loader;

namespace DigitalWorkstation.Launcher;

public static class AssemblyLoader
{
    private static readonly Lock Gate = new();
    private static bool _initialized;

    public static void Initialize()
    {
        lock (Gate)
        {
            if (_initialized) return;
            AssemblyLoadContext.Default.Resolving += ManagedAssemblyResolver.Resolve;
            AssemblyLoadContext.Default.ResolvingUnmanagedDll += NativeLibraryResolver.Resolve;
            _initialized = true;
        }
    }
}

internal static class RuntimePaths
{
    internal static readonly string Libraries = Path.Combine(AppContext.BaseDirectory, "libraries");
    internal static readonly string Core = Path.Combine(AppContext.BaseDirectory, "core");
}

internal static class ManagedAssemblyResolver
{
    private static readonly string[] Roots = [RuntimePaths.Core, RuntimePaths.Libraries];

    internal static Assembly? Resolve(AssemblyLoadContext context, AssemblyName identity)
    {
        if (identity.Name is not { } name || Path.GetFileName(name) != name) return null;
        var culture = identity.CultureName ?? "";
        if (Path.GetFileName(culture) != culture || culture is "." or "..") return null;
        if (name is "DigitalWorkstation.Host" or "DigitalWorkstation.Host.resources")
        {
            var path = Path.Combine(AppContext.BaseDirectory, culture, name + ".dll");
            return File.Exists(path) ? context.LoadFromAssemblyPath(path) : null;
        }
        foreach (var root in Roots)
        {
            var path = Path.Combine(root, culture, name + ".dll");
            if (File.Exists(path)) return context.LoadFromAssemblyPath(path);
        }
        return null;
    }
}

internal static class NativeLibraryResolver
{
    internal static nint Resolve(Assembly assembly, string name)
    {
        if (Path.GetFileName(name) != name) return 0;
        string[] rids = OperatingSystem.IsMacOS()
            ? [RuntimeInformation.RuntimeIdentifier, "osx"]
            : [RuntimeInformation.RuntimeIdentifier];
        var extension = OperatingSystem.IsWindows() ? ".dll" : OperatingSystem.IsMacOS() ? ".dylib" : ".so";
        foreach (var rid in rids)
        {
            var directory = Path.Combine(RuntimePaths.Libraries, "runtimes", rid, "native");
            foreach (var file in new[] { name, name + extension, "lib" + name + extension })
            {
                var path = Path.Combine(directory, file);
                if (File.Exists(path) && NativeLibrary.TryLoad(path, out var handle)) return handle;
            }
        }
        return 0;
    }
}
