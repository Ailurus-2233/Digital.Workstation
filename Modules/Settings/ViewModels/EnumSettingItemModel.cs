using DigitalWorkstation.Core.Abstractions.Settings;
using DigitalWorkstation.Core.Resource;

namespace DigitalWorkstation.Settings.ViewModels;

public sealed class EnumSettingItemModel : ChoiceSettingItemModel
{
    public EnumSettingItemModel(SettingItemContribution contribution, ISettingsService settings) : base(contribution, settings)
    {
        var options = Enum.GetValues(ValueType).Cast<object>().Select(value => new Option(value,
            ResourceText.Get(contribution.ResourceType, $"{NameKey}{Enum.GetName(ValueType, value)}"))).ToArray();
        var saved = GetValue();
        SetChoices(options, saved, saved);
    }
}
