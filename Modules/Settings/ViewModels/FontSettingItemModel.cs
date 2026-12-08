using Avalonia;
using Avalonia.Media;
using DigitalWorkstation.Core.Abstractions.Settings;
using DigitalWorkstation.Core.Framework.Resources;
using DigitalWorkstation.Core.UIPackage;

namespace DigitalWorkstation.Settings.ViewModels;

public sealed class FontSettingItemModel : ChoiceSettingItemModel
{
    public FontSettingItemModel(SettingItemContribution contribution, ISettingsService settings)
        : base(contribution, settings)
    {
        var choices = new List<Option> { new(ApplicationFont.SystemDefault, FrameworkResources.SystemDefaultFont) };
        if (Application.Current is not null)
            choices.AddRange(FontManager.Current.SystemFonts.Select(family => family.Name)
                .Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.CurrentCultureIgnoreCase)
                .Select(name => new Option(name, name)));
        var savedName = GetValue() as string;
        var saved = choices.FirstOrDefault(choice => string.Equals((string)choice.Value, savedName,
            StringComparison.OrdinalIgnoreCase)) ?? choices[0];
        SetChoices(choices, saved.Value, saved.Value);
    }
}
