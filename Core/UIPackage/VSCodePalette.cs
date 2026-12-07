using Avalonia.Controls;

namespace DigitalWorkstation.Core.UIPackage;

// 保留旧布局调用的入口，颜色与内置布局共用同一个 JSON 来源。
public static class VSCodePalette
{
    public static void ApplyTo(IResourceDictionary resources) =>
        ApplicationPalette.Current.Resolve("Original").ApplyTo(resources);
}
