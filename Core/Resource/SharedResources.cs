namespace DigitalWorkstation.Core.Resource;

/// <summary>
///     跨模块共享的产品文案。
/// </summary>
public static class SharedResources
{
    /// <summary>
    ///     产品显示名称
    /// </summary>
    public static string ProductName => ResourceText.Get(typeof(SharedResources), nameof(ProductName));
    public static string ApplicationMenuTitle => ResourceText.Get(typeof(SharedResources), nameof(ApplicationMenuTitle));

    public static string MenuFileTitle => ResourceText.Get(typeof(SharedResources), nameof(MenuFileTitle));
    public static string MenuHelpTitle => ResourceText.Get(typeof(SharedResources), nameof(MenuHelpTitle));
    public static string MenuExitTitle => ResourceText.Get(typeof(SharedResources), nameof(MenuExitTitle));
    public static string MenuAboutTitle => ResourceText.Get(typeof(SharedResources), nameof(MenuAboutTitle));
    public static string AboutWindowTitle => ResourceText.Get(typeof(SharedResources), nameof(AboutWindowTitle));
}
