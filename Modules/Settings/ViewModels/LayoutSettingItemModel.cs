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
        var catalog = LayoutCatalog.Current ?? LayoutCatalog.Discover();
        var saved = GetValue() as string;
        if (string.IsNullOrWhiteSpace(saved)) saved = catalog.Select(null)?.Id;
        var choices = catalog.Layouts.Select(layout =>
        {
            var key = NameKey + layout.Id;
            var name = ResourceText.Get(_contribution.ResourceType, key);
            return new Option(layout.Id, name == key ? layout.Id : name);
        }).ToArray();
        foreach (var id in new[] { saved, draft }.OfType<string>())
            if (!choices.Any(choice => string.Equals(choice.Value as string, id, StringComparison.OrdinalIgnoreCase)))
                choices = [.. choices, new Option(id, id + "（不可用）")];
        SetChoices(choices, saved, draft ?? saved);
    }
}
