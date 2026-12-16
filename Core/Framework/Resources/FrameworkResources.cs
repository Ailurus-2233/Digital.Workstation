using DigitalWorkstation.Core.Resource;

namespace DigitalWorkstation.Core.Framework.Resources;

/// <summary>
///     所属模块的界面文案；中性资源为中文，en-US 为英文。
/// </summary>
public static class FrameworkResources
{
    public static string SaveChanges => ResourceText.Get(typeof(FrameworkResources), nameof(SaveChanges));
    public static string DiscardChanges => ResourceText.Get(typeof(FrameworkResources), nameof(DiscardChanges));
    public static string CancelClose => ResourceText.Get(typeof(FrameworkResources), nameof(CancelClose));
    public static string InterfaceFontName => ResourceText.Get(typeof(FrameworkResources), nameof(InterfaceFontName));
    public static string SystemDefaultFont => ResourceText.Get(typeof(FrameworkResources), nameof(SystemDefaultFont));

    public static string InterfacePaletteName => ResourceText.Get(typeof(FrameworkResources), nameof(InterfacePaletteName));

    /// <summary>
    ///     命令面板输入框的水印
    /// </summary>
    public static string CommandPaletteWatermark => ResourceText.Get(typeof(FrameworkResources), nameof(CommandPaletteWatermark));

    /// <summary>
    ///     命令面板无匹配结果时的空态文案
    /// </summary>
    public static string NoMatchingCommands => ResourceText.Get(typeof(FrameworkResources), nameof(NoMatchingCommands));

    /// <summary>
    ///     设置页"常规"分组的显示名（Framework 预置设置分组）
    /// </summary>
    public static string SettingsGeneralGroupName => ResourceText.Get(typeof(FrameworkResources), nameof(SettingsGeneralGroupName));

    /// <summary>
    ///     设置项"语言"的显示名（Framework 预置）
    /// </summary>
    public static string SettingsLanguageName => ResourceText.Get(typeof(FrameworkResources), nameof(SettingsLanguageName));

    /// <summary>
    ///     语言设置项成员 ZhCN 的显示名（键按「设置项名称键 + 成员名」约定生成）
    /// </summary>
    public static string SettingsLanguageNameZhCN => ResourceText.Get(typeof(FrameworkResources), nameof(SettingsLanguageNameZhCN));

    /// <summary>
    ///     语言设置项成员 EnUS 的显示名（同上约定）
    /// </summary>
    public static string SettingsLanguageNameEnUS => ResourceText.Get(typeof(FrameworkResources), nameof(SettingsLanguageNameEnUS));
}
