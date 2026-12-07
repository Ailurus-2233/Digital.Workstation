using CommunityToolkit.Mvvm.ComponentModel;
using DigitalWorkstation.Core.Abstractions.Settings;

namespace DigitalWorkstation.Settings.ViewModels;

public abstract partial class ChoiceSettingItemModel(SettingItemContribution contribution, ISettingsService settings)
    : SettingItemModel(contribution, settings)
{
    public sealed record Option(object Value, string DisplayName);
    private Option? _savedOption;
    [ObservableProperty] private IReadOnlyList<Option> _options = [];
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasDraft))] private Option? _selectedOption;

    protected void SetChoices(IReadOnlyList<Option> choices, object? saved, object? selection)
    {
        _savedOption = choices.FirstOrDefault(o => Equals(o.Value, saved));
        if (!Options.SequenceEqual(choices)) Options = choices;
        SelectedOption = choices.FirstOrDefault(o => Equals(o.Value, selection)) ?? _savedOption;
    }

    public override bool HasDraft => SelectedOption is not null && SelectedOption != _savedOption;

    protected override void AcceptDraft() => _savedOption = SelectedOption;
    internal override object? DraftValue => SelectedOption?.Value;
}
