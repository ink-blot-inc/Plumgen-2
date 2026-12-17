using CommunityToolkit.Mvvm.ComponentModel;
using Plumgen.App.Dialogs;
using Plumgen.App.Shell;
using Plumgen.Core;
using Plumgen.Core.Biomes;
using Plumgen.Core.Common;
using Plumgen.Core.GameData;
using Plumgen.Core.Validation;
using Plumgen.GameFiles;
using Plumgen.GameFiles.GameData;
using Plumgen.GameFiles.Settings;

namespace Plumgen.App.BuildBiomes;

/// <summary>applies validation rules across all biomes as one undo step.</summary>
public sealed partial class ValidationViewModel : ViewModelBase
{
    private readonly Project _project;
    private readonly StatusBarViewModel _status;
    private readonly IDialogService _dialogs;
    private readonly EditHistory _history;
    private readonly TemplateChoiceViewModel _template;
    private readonly SettingsStore _settings;
    private readonly PythonRandom _random;
    private readonly Action _showAgain;

    // reuse the previous selection for the rest of the session.
    private IReadOnlySet<string>? _lastChoices;

    // repeated validation can compound changes such as halving density.
    private bool _validated;
    private double _vloMultiplier = ValidationOptions.DefaultVloMultiplier;

    /// <param name="random">random generator shared with biome generation.</param>
    /// <param name="showAgain">refreshes the biome list after validation.</param>
    public ValidationViewModel(Project project, StatusBarViewModel status, IDialogService dialogs, EditHistory history,
        TemplateChoiceViewModel template, SettingsStore settings, PythonRandom random, Action showAgain)
    {
        _project = project;
        _status = status;
        _dialogs = dialogs;
        _history = history;
        _template = template;
        _settings = settings;
        _random = random;
        _showAgain = showAgain;
        Settings = ValidationSettingsSetting.Read(settings.Settings);
    }

    /// <summary>the advanced settings in use.</summary>
    public ValidationSettings Settings { get; private set; }

    /// <summary>
    /// opens validation before spawner. clear the option after a successful run and confirm before repeating it.
    /// </summary>
    [ObservableProperty]
    public partial bool ValidateOnNext { get; set; } = true;

    private bool _untickingQuietly;

    /// <summary>
    /// highlights the checkbox after cancellation so users can disable optional validation and continue.
    /// </summary>
    [ObservableProperty]
    public partial bool NeedsAttention { get; private set; }

    partial void OnValidateOnNextChanged(bool value)
    {
        NeedsAttention = false; // clicked: noticed
        if (value && _validated && !_untickingQuietly)
        {
            _ = ConfirmValidateAgainAsync();
        }
    }

    private async Task ConfirmValidateAgainAsync()
    {
        if (!await _dialogs.ConfirmAsync("Validate Again?",
                "You’ve already validated these biomes. Running the same fixes again can compound their effects. " +
                "For example, halving density twice leaves a quarter of the original density.\n\nValidate again before opening Spawner?"))
        {
            ValidateOnNext = false;
        }
    }

    /// <summary>
    /// runs mandatory crash fixes before entering spawner and opens the validation dialog if requested. cancellation
    /// keeps the editor on step 1.
    /// </summary>
    public async Task<bool> BeforeStep2Async()
    {
        if (_project.Biomes.Count == 0)
        {
            return true;
        }
        IReadOnlySet<string> ticked = ValidationOptions.RequiredKeys;
        if (ValidateOnNext)
        {
            var options = new ValidateOptionsViewModel(_project.Biomes.Count, _lastChoices ?? ValidationOptions.DefaultKeys,
                Settings.Changed.Count, EditSettingsAsync, _vloMultiplier);
            if (!await _dialogs.AskValidationOptionsAsync(options))
            {
                _status.Show("Validation cancelled. To continue with only the required crash fixes, clear Validate all biomes and choose Next.");
                NeedsAttention = true;
                return false;
            }
            if (options.VloMultiplier.Value is { } multiplier)
            {
                _vloMultiplier = multiplier;
            }
            _lastChoices = ticked = options.Ticked();
            // prevent repeated adjustments from compounding on the next visit.
            _untickingQuietly = true;
            ValidateOnNext = false;
            _untickingQuietly = false;
        }
        return await ValidateAsync(ticked);
    }

    /// <summary>
    /// applies <paramref name="ticked"/> and mandatory crash fixes to every biome. returns false on failure.
    /// </summary>
    public async Task<bool> ValidateAsync(IReadOnlySet<string> ticked)
    {
        // only the tree, grass and flower additions need prop settings from the template.
        BiomeTemplate? template = null;
        if (ticked.Overlaps([ValidationOptions.AddTrees, ValidationOptions.AddGrass, ValidationOptions.AddFlowers])
            && (template = await _template.LoadAsync()) is null)
        {
            return false; // it says why
        }
        Func<PropCategory, IReadOnlyList<string>> modelsFor = _template.GenerateFromTemplate && template is not null ? template.ModelsIn : StandardLists.ModelsFor;
        UndoPoint before = _history.Before(_project.Biomes);
        ValidationReport report = new BiomeValidator(_random, Settings, _vloMultiplier,
            ticked.Contains(ValidationOptions.Vlo) ? PreviewData.Reference : null)
            .Validate(_project.Biomes, ticked, template, modelsFor);
        _validated = true;
        if (report.ChangedAnything)
        {
            _history.Done("Validate all biomes", before);
            _showAgain();
            _status.Show($"Validated {_project.Biomes.Count} {(_project.Biomes.Count == 1 ? "biome" : "biomes")}. Changes by fix: {report.Summary()}. Press Ctrl+Z to undo.");
            Log.Info($"Validated biomes: {report.Summary()}");
        }
        return true;
    }

    // save advanced settings and return the number of values that differ from their defaults.
    private async Task<int> EditSettingsAsync()
    {
        var editor = new ValidationSettingsViewModel(Settings);
        if (await _dialogs.EditValidationSettingsAsync(editor) && editor.Result() is { } changed)
        {
            Settings = changed;
            ValidationSettingsSetting.Write(_settings.Settings, changed);
            if (!_settings.Save())
            {
                await _dialogs.TellAsync("Couldn't Save Settings",
                    "PLUMGEN couldn’t save user_settings.json. Your settings apply until you close the app. See plumgen.log for details.");
            }
        }
        return Settings.Changed.Count;
    }
}
