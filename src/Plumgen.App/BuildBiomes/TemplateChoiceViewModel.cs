using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Plumgen.App.Shell;
using Plumgen.Core;
using Plumgen.Core.Biomes;
using Plumgen.Core.Editing;
using Plumgen.GameFiles;
using Plumgen.GameFiles.Templates;

namespace Plumgen.App.BuildBiomes;

/// <summary>
/// supplies suggested props from the selected csv template and optionally limits the model and placement lists to its
/// entries.
/// </summary>
public sealed partial class TemplateChoiceViewModel : ViewModelBase
{
    /// <summary>default template for new workspaces.</summary>
    public const string DefaultTemplate = "_Vanilla+Pre NMS.csv";

    /// <summary>recognized templates that bypass the custom-template prompt.</summary>
    public static IReadOnlyList<string> BuiltInTemplates { get; } =
    [
        "_FoundPathAtlas_v3.csv", "_Vanilla+Pre NMS.csv", "Barren_v3.csv", "Cave_v3.csv", "Dead_v3.csv", "Frozen_v3.csv", "Lava_v3.csv",
        "Lush_v3.csv", "Radioactive_v3.csv", "Scorched_v3.csv", "Swamp_v3.csv", "Toxic_v3.csv", "Underwater_v3.csv", "Weird_v3.csv",
        "WorldsPart1_v3.csv", "WorldsPart2_DeepWater_v3.csv", "WorldsPart2_Reg_v3.csv",
    ];

    private readonly Project _project;
    private readonly AppFolders _folders;
    private readonly StatusBarViewModel _status;
    private readonly Dialogs.IDialogService _dialogs;
    private readonly EditHistory _history;
    private readonly Action<PickLists> _pickListsChanged;
    private readonly Action _suggestionsChanged;
    private BiomeTemplate? _loaded;

    /// <param name="pickListsChanged">called when the models and placement lists should change.</param>
    /// <param name="suggestionsChanged">called after every prop got new suggestions.</param>
    public TemplateChoiceViewModel(Project project, AppFolders folders, StatusBarViewModel status, Dialogs.IDialogService dialogs,
        EditHistory history, Action<PickLists> pickListsChanged, Action suggestionsChanged)
    {
        _project = project;
        _folders = folders;
        _status = status;
        _dialogs = dialogs;
        _history = history;
        _pickListsChanged = pickListsChanged;
        _suggestionsChanged = suggestionsChanged;
        Templates = TemplateFiles();
        SelectedTemplate = Templates.Contains(DefaultTemplate) ? DefaultTemplate : Templates.FirstOrDefault();
    }

    /// <summary>available csv files in the workspace's template folder.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<string> Templates { get; private set; }

    /// <summary>refreshes the template list and preserves the current choice.</summary>
    public void ReloadList()
    {
        string? selected = SelectedTemplate;
        _loaded = null; // invalidate the cache because a template can be regenerated under the same name.
        // ignore the transient selection change while replacing the dropdown items.
        _reloading = true;
        try
        {
            Templates = TemplateFiles();
            SelectedTemplate = selected;
        }
        finally
        {
            _reloading = false;
        }
        if (selected is null || !Templates.Contains(selected))
        {
            SelectedTemplate = Templates.FirstOrDefault();
        }
    }

    private bool _reloading;

    private List<string> TemplateFiles() => Directory.Exists(_folders.BiomeTemplates)
        ? Directory.GetFiles(_folders.BiomeTemplates, "*.csv").Select(Path.GetFileName).OfType<string>().Order(StringComparer.Ordinal).ToList()
        : [];

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RefreshSuggestionsCommand))]
    public partial string? SelectedTemplate { get; set; }

    /// <summary>'list this template's models &amp; placements' (instead of the standard ones).</summary>
    [ObservableProperty]
    public partial bool ListTemplateModels { get; set; }

    /// <summary>disables template controls during a read.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RefreshSuggestionsCommand))]
    public partial bool IsLoading { get; private set; }

    /// <summary>samples distinct models from the template when generating biomes or adding props.</summary>
    [ObservableProperty]
    public partial bool GenerateFromTemplate { get; set; }

    partial void OnGenerateFromTemplateChanged(bool value) => _ = ConfirmGenerateFromTemplateAsync();

    // ask before generating from an unfamiliar template. declining clears the checkbox.
    private async Task ConfirmGenerateFromTemplateAsync()
    {
        if (!GenerateFromTemplate)
        {
            _status.Show("New biomes and props will use the standard model list again.");
            return;
        }
        if (SelectedTemplate is { } name && !BuiltInTemplates.Contains(name) && !await Dialogs.DialogServiceExtensions.ConfirmAsync(_dialogs,
                "Custom Biome Template (CSV)",
                $"'{name}' is not one of the biome templates (csv) that ship with PLUMGEN.\n\n" +
                "If it lists custom or outdated models, your mod may show missing or broken props. " +
                "Custom models also need their own PAK file installed to appear in-game.\n\n" +
                "Generate new props from this template anyway?"))
        {
            GenerateFromTemplate = false;
            return;
        }
        _status.Show($"New biomes and props will be generated from '{SelectedTemplate}'.");
    }

    partial void OnSelectedTemplateChanged(string? value)
    {
        if (_reloading)
        {
            return;
        }
        _ = UpdatePickListsAsync();
        if (GenerateFromTemplate)
        {
            _ = ConfirmGenerateFromTemplateAsync(); // confirm each new template separately.
        }
    }

    partial void OnListTemplateModelsChanged(bool value) => _ = UpdatePickListsAsync();

    private bool CanRefresh => SelectedTemplate is not null && !IsLoading;

    /// <summary>refreshes suggestions for all props by matching model paths against the active template.</summary>
    [RelayCommand(CanExecute = nameof(CanRefresh))]
    private async Task RefreshSuggestionsAsync()
    {
        if (await LoadAsync() is not { } template)
        {
            return;
        }
        UndoPoint before = _history.Before(_project.Biomes);
        int withSuggestions = SuggestedProps.Refresh(_project.Biomes, template);
        _history.Done("Refresh suggested props", before);
        int props = _project.Biomes.Sum(biome => biome.AllProps.Count());
        _suggestionsChanged();
        _status.Show($"Suggested props refreshed from '{template.Name}': {withSuggestions} of {props} props have suggestions.");
    }

    /// <summary>
    /// caches the selected template after the first successful read. reports errors and returns null on failure.
    /// </summary>
    public async Task<BiomeTemplate?> LoadAsync()
    {
        if (SelectedTemplate is not { } name)
        {
            _status.ShowError($"No biome template (csv): put a .csv file in '{Path.GetFileName(_folders.BiomeTemplates)}'.");
            return null;
        }
        if (_loaded?.Name == name)
        {
            return _loaded;
        }

        IsLoading = true;
        string path = Path.Combine(_folders.BiomeTemplates, name);
        try
        {
            // read large templates off the ui thread.
            BiomeTemplate template = await Task.Run(() => BiomeTemplateFile.Load(path));
            _loaded = template;
            return template;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or FormatException)
        {
            Log.Error($"Reading the biome template (csv) '{path}' failed.", e);
            _status.ShowError($"Can't read the biome template (csv) '{name}': {e.Message} (details in plumgen.log)");
            return null;
        }
        finally
        {
            IsLoading = false;
        }
    }

    private async Task UpdatePickListsAsync()
    {
        if (!ListTemplateModels)
        {
            _pickListsChanged(PickLists.Standard);
            return;
        }
        BiomeTemplate? template = await LoadAsync();
        if (template is null)
        {
            ListTemplateModels = false; // restore the standard lists after a failed read.
        }
        else if (ListTemplateModels && template.Name == SelectedTemplate)
        {
            _pickListsChanged(PickLists.From(template));
            _status.Show($"The Models and Placement lists now show the models and placements of '{template.Name}'.");
        }
    }
}
