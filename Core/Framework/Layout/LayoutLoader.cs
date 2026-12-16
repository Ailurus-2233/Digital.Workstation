using DigitalWorkstation.Core.Abstractions.Layout;
using System.Runtime.Loader;

namespace DigitalWorkstation.Core.Framework.Layout;

public static class LayoutLoader
{
    public static ILayout Load(LayoutDescriptor layout)
    {
        var assembly = AssemblyLoadContext.Default.LoadFromAssemblyPath(layout.FilePath);
        var entry = assembly.GetType(layout.EntryType, throwOnError: true)!;
        return (ILayout)Activator.CreateInstance(entry)!;
    }
}
