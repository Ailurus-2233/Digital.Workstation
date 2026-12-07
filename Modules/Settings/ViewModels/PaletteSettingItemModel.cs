using Avalonia;
using DigitalWorkstation.Core.Abstractions.Settings;
using DigitalWorkstation.Core.UIPackage;

namespace DigitalWorkstation.Settings.ViewModels;

public sealed class PaletteSettingItemModel : ChoiceSettingItemModel
{
    private readonly ApplicationPalette _catalog;
    private Application? _preview;
    private bool _refreshing;

    public PaletteSettingItemModel(SettingItemContribution contribution, ISettingsService settings)
        : this(contribution, settings, ApplicationPalette.Current) { }

    internal PaletteSettingItemModel(SettingItemContribution contribution, ISettingsService settings, ApplicationPalette catalog)
        : base(contribution, settings)
    {
        _catalog = catalog;
        Refresh();
        PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(SelectedOption) && !_refreshing && SelectedOption != null)
                ApplyPreview();
        };
    }

    internal void BeginPreview(Application app)
    {
        _preview = app;
        _catalog.Reloaded += Refresh;
        Refresh();
    }

    internal void EndPreview()
    {
        _catalog.Reloaded -= Refresh;
        if (_preview is { } app) _catalog.Apply(app, GetValue() as string);
        _preview = null;
    }

    private void Refresh()
    {
        var saved = _catalog.Resolve(GetValue() as string).Id;
        var selection = HasDraft ? SelectedOption?.Value : saved;
        _refreshing = true;
        try { SetChoices(_catalog.Choices.Select(p => new Option(p.Id, p.DisplayName)).ToArray(), saved, selection); }
        finally { _refreshing = false; }
        ApplyPreview();
    }

    private void ApplyPreview()
    {
        if (_preview is { } app)
            _catalog.Apply(app, HasDraft ? SelectedOption?.Value as string : GetValue() as string);
    }
}
