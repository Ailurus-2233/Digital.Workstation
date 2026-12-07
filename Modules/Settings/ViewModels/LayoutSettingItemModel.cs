using DigitalWorkstation.Core.Abstractions.Settings;
using DigitalWorkstation.Core.Framework.Layout;
using DigitalWorkstation.Core.Resource;

namespace DigitalWorkstation.Settings.ViewModels;

public sealed class LayoutSettingItemModel : ChoiceSettingItemModel
{
    private readonly SettingItemContribution _contribution;
    public LayoutSettingItemModel(SettingItemContribution contribution, ISettingsService settings) : base(contribution, settings)
    {
        _contribution = contribution;
        Refresh();
    }

    public void Refresh()
    {
        var draft = HasDraft ? SelectedOption?.Value : null;
        var catalog = LayoutCatalog.Discover();
        var saved = catalog.Select(GetValue() as string)?.Id;
        var choices = catalog.Layouts.Select(layout =>
        {
            var key = NameKey + layout.Id;
            var name = ResourceText.Get(_contribution.ResourceType, key);
            return new Option(layout.Id, name == key ? layout.Id : name);
        }).ToArray();
        SetChoices(choices, saved, draft ?? saved);
    }
}
