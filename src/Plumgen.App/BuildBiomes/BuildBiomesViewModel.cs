using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Plumgen.App.Dialogs;
using Plumgen.App.Shell;
using Plumgen.Core;
using Plumgen.Core.Biomes;
using Plumgen.Core.Common;
using Plumgen.Core.Editing;
using Plumgen.GameFiles;
using Plumgen.GameFiles.GameData;
using Plumgen.GameFiles.Import;

namespace Plumgen.App.BuildBiomes;

/// <summary>
/// coordinates the biome editor panels. selecting a biome updates the prop lists, and selecting a prop loads its
/// editable attributes.
/// </summary>
public sealed partial class BuildBiomesViewModel : ViewModelBase
{
    private readonly SettingsStore _settings;
    private readonly Project _project;
    private readonly AppFolders _folders;
    private readonly StatusBarViewModel _status;
    private readonly IDialogService _dialogs;
    private readonly EditHistory _history;

    /// <param name="settings">optional store for generation preferences.</param>
    /// <param name="random">inject a seeded generator for reproducible results.</param>
    public BuildBiomesViewModel(Project project, AppFolders folders, StatusBarViewModel status, IDialogService dialogs,
        SettingsStore? settings = null, PythonRandom? random = null)
    {
        _project = project;
        _folders = folders;
        _status = status;
        _dialogs = dialogs;
        _history = new EditHistory(project);
        PropLists =
        [
            new(PropCategory.DistantObjects, "Distant Objects", "Distant Object", "Seen from very far away: big trees, huge rocks", OnPropSelected, AddPropAsync),
            new(PropCategory.Landmarks, "Landmarks", "Landmark", "Large props: trees, big rocks, buildings", OnPropSelected, AddPropAsync),
            new(PropCategory.Objects, "Objects", "Object", "Medium props: bushes, boulders", OnPropSelected, AddPropAsync),
            new(PropCategory.DetailObjects, "Detail Objects", "Detail Object", "Small props close to the player: grass, flowers, pebbles", OnPropSelected, AddPropAsync),
        ];
        Editor = new PropEditorViewModel(status, _history, OnPropEdited);
        Template = new TemplateChoiceViewModel(project, folders, status, dialogs, _history, Editor.UsePickLists, ShowSelectedBiomeAgain);
        _settings = settings ??= SettingsStore.InMemory();
        MakeTemplate = new MakeTemplateViewModel(folders, status, dialogs, Template, settings);
        Preview = new PreviewViewModel(PreviewData.Reference, dialogs, SelectProp, OnColoursChanged);
        Biomes = new BiomeListViewModel(project, status, dialogs, _history,
            _ => ShowSelectedBiomeAgain(), SelectFirstPropMatching);
        Biomes.ColourBy(Preview.LevelOf);
        Biomes.Renamed += RefreshPreview;
        Biomes.Show(project.Biomes.FirstOrDefault());
        Presets = new PresetsViewModel(project, folders, status, dialogs, _history, () => Biomes.SelectedBiome, Biomes.Show);
        Random = random ??= new PythonRandom();
        Generation = new GenerationViewModel(project, status, dialogs, _history, Template, settings,
            random, () => Biomes.SelectedBiome, Biomes.Show, ShowAddedProps);
        Validation = new ValidationViewModel(project, status, dialogs, _history, Template, settings, random, () => ShowAgain(CurrentSelection()));
        Bulk = new BulkEditViewModel(project, status, dialogs, _history, Editor, () => Biomes.SelectedBiome,
            () => ShowAgain(CurrentSelection()));
        // editing filename requires the model picker on the models & suggested tab.
        Editor.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(PropEditorViewModel.SelectedAttribute) && Editor.SelectedAttribute?.Name == "Filename")
            {
                RightTabIndex = ModelsTab;
            }
        };
        _history.TrackSelection(CurrentSelection);
        _history.Steps.Changed += OnHistoryChanged;
    }

    /// <summary>panel 1: the biomes.</summary>
    public BiomeListViewModel Biomes { get; }

    /// <summary>shared random generator for biome creation, validation and export.</summary>
    public PythonRandom Random { get; }

    /// <summary>the four prop lists for the selected biome.</summary>
    public IReadOnlyList<PropListViewModel> PropLists { get; }

    /// <summary>panels 3 to 5: the selected prop's attributes, the value box, placements, models and suggestions.</summary>
    public PropEditorViewModel Editor { get; }

    /// <summary>supplies suggested props and optional model and placement lists.</summary>
    public TemplateChoiceViewModel Template { get; }

    /// <summary>panel 5's open tab: 0 = preview, 1 = models &amp; suggested.</summary>
    [ObservableProperty]
    public partial int RightTabIndex { get; set; }

    /// <summary>the 'models &amp; suggested' tab's <see cref="RightTabIndex"/>.</summary>
    public const int ModelsTab = 1;

    /// <summary>creates a csv template from imported biomes.</summary>
    public MakeTemplateViewModel MakeTemplate { get; }

    /// <summary>saving and loading biome presets.</summary>
    public PresetsViewModel Presets { get; }

    /// <summary>map, side view, performance estimates and comparisons with vanilla biomes.</summary>
    public PreviewViewModel Preview { get; }

    /// <summary>generates biomes and adds props using the current density settings.</summary>
    public GenerationViewModel Generation { get; }

    /// <summary>'validate all biomes' before step 2.</summary>
    public ValidationViewModel Validation { get; }

    /// <summary>requests navigation to spawner.</summary>
    public event Func<Task>? NextRequested;

    [RelayCommand(CanExecute = nameof(ImportIdle))]
    private Task NextAsync() => NextRequested?.Invoke() ?? Task.CompletedTask;

    /// <summary>'apply to many props...'.</summary>
    public BulkEditViewModel Bulk { get; }

    // refresh the prop lists after a selection or suggestion change.
    private void ShowSelectedBiomeAgain()
    {
        foreach (PropListViewModel list in PropLists)
        {
            list.Show(Biomes.SelectedBiome);
        }
        ListWithSelection = null;
        Editor.Clear();
        Preview.Show(Biomes.SelectedBiome, null);
    }

    private Task AddPropAsync(PropListViewModel list, bool everyBiome) => Generation.AddAsync(list, everyBiome);

    // select the newly appended prop in its list.
    private void ShowAddedProps(PropCategory category)
    {
        foreach (Biome biome in _project.Biomes)
        {
            Biomes.Refresh(biome); // adding to every biome affects all counts and ratings.
        }
        ShowSelectedBiomeAgain();
        PropListViewModel list = PropLists.Single(list => list.Category == category);
        if (list.Rows.Count > 0)
        {
            list.SelectedRow = list.Rows[^1];
        }
    }

    // refresh the selected biome's rating and preview after an edit.
    private void RefreshPreview()
    {
        if (Biomes.SelectedBiome is { } biome)
        {
            Biomes.Refresh(biome);
        }
        Preview.Show(Biomes.SelectedBiome, ListWithSelection?.SelectedRow is { } row ? new PreviewHighlight(ListWithSelection.Category, row.Index) : null);
    }

    // recalculate row colours when the rating options change.
    private void OnColoursChanged() => Biomes.ColourBy(Preview.LevelOf);

    // select the prop represented by the clicked bar.
    private void SelectProp(PropCategory category, int index)
    {
        PropListViewModel list = PropLists.Single(list => list.Category == category);
        if (index < list.Rows.Count)
        {
            list.SelectedRow = list.Rows[index];
        }
    }

    // prop selection

    /// <summary>
    /// the list containing the current selection. only one prop can be selected across all four lists.
    /// </summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(DeletePropCommand), nameof(DuplicatePropCommand))]
    public partial PropListViewModel? ListWithSelection { get; private set; }

    private void OnPropSelected(PropListViewModel list, PropRow row)
    {
        foreach (PropListViewModel other in PropLists.Where(other => other != list))
        {
            other.SelectedRow = null;
        }
        ListWithSelection = list;
        if (Biomes.SelectedBiome is { } biome)
        {
            Editor.Show(biome, list.Category, row.Index);
        }
        Preview.HighlightProp(new PreviewHighlight(list.Category, row.Index));
    }

    private void OnPropEdited(PropCategory category, int index)
    {
        if (Biomes.SelectedBiome is { } biome)
        {
            PropLists.Single(list => list.Category == category).Update(index, biome.PropsIn(category)[index]);
        }
        RefreshPreview();
    }

    // select the first matching prop in the next biome.
    private void SelectFirstPropMatching(Biome biome, string search)
    {
        foreach (PropListViewModel list in PropLists)
        {
            if (list.Rows.FirstOrDefault(row => Biome.ModelContains(row.Prop, search)) is { } row)
            {
                list.SelectedRow = row;
                return;
            }
        }
    }

    private bool HasSelectedProp => ListWithSelection?.SelectedRow is not null;

    [RelayCommand(CanExecute = nameof(HasSelectedProp))]
    private void DeleteProp()
    {
        if (ListWithSelection is not { SelectedRow: { } row } list || Biomes.SelectedBiome is not { } biome)
        {
            return;
        }
        UndoPoint before = _history.Before(biome);
        biome.PropsIn(list.Category).RemoveAt(row.Index);
        _history.Done($"Delete {list.OneProp}", before);
        list.Show(biome);
        ListWithSelection = null;
        Editor.Clear();
        RefreshPreview();
        _status.Show($"Deleted {list.OneProp} '{row.Label}'.");
    }

    [RelayCommand(CanExecute = nameof(HasSelectedProp))]
    private void DuplicateProp()
    {
        if (ListWithSelection is not { SelectedRow: { } row } list || Biomes.SelectedBiome is not { } biome)
        {
            return;
        }
        UndoPoint before = _history.Before(biome);
        biome.PropsIn(list.Category).Add(row.Prop);
        _history.Done("Duplicate prop", before);
        list.Show(biome);
        list.SelectedRow = list.Rows[^1];
        RefreshPreview();
        _status.Show($"Duplicated {list.OneProp} '{row.Label}' (the copy is at the end of its list, selected).");
    }

    // undo and redo

    /// <summary>undo label for the latest edit, or an empty string when the history is empty.</summary>
    public string UndoLabel => _history.Steps.NextUndo is { } step ? $"\u21B6 Undo: {step}" : "";

    /// <summary>redo label for the next available edit, or an empty string when no edits can be redone.</summary>
    public string RedoLabel => _history.Steps.NextRedo is { } step ? $"\u21B7 Redo: {step}" : "";

    public bool CanUndo => _history.Steps.CanUndo;

    public bool CanRedo => _history.Steps.CanRedo;

    [RelayCommand(CanExecute = nameof(CanUndo))]
    private void Undo() => ShowUndoneOrRedone(_history.Undo(), "Undid");

    [RelayCommand(CanExecute = nameof(CanRedo))]
    private void Redo() => ShowUndoneOrRedone(_history.Redo(), "Redid");

    private void OnHistoryChanged()
    {
        UndoCommand.NotifyCanExecuteChanged();
        RedoCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(UndoLabel));
        OnPropertyChanged(nameof(RedoLabel));
        OnPropertyChanged(nameof(CanUndo));
        OnPropertyChanged(nameof(CanRedo));
    }

    private EditorSelection CurrentSelection() => new(
        Biomes.SelectedBiome, ListWithSelection?.Category, ListWithSelection?.SelectedRow?.Index, Editor.SelectedAttribute?.Name);

    // restore the selection that belongs to the restored data.
    private void ShowUndoneOrRedone(UndoStep<EditorSelection>? step, string done)
    {
        if (step is null)
        {
            return;
        }
        ShowAgain(step.Selection);
        _status.Show($"{done}: {step.Description}.");
    }

    // refresh the project and restore the selected biome, prop and attribute.
    private void ShowAgain(EditorSelection selection)
    {
        Biome? biome = selection.Biome is { } selected && _project.Biomes.Contains(selected) ? selected : null;
        Biomes.Show(biome);
        ShowSelectedBiomeAgain(); // even the current biome can have a different set of props after undo.
        PropListViewModel? list = PropLists.FirstOrDefault(list => list.Category == selection.Category);
        if (list is not null && selection.PropIndex is int index && index < list.Rows.Count)
        {
            list.SelectedRow = list.Rows[index];
            Editor.SelectedAttribute = Editor.Attributes.FirstOrDefault(row => row.Name == selection.Attribute);
        }
    }

    // import

    /// <summary>disables the import button while a batch is running.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ImportCommand), nameof(ChooseFoldersCommand), nameof(UpdateSeveralModsCommand), nameof(NextCommand))]
    public partial bool IsImporting { get; private set; }

    public string ImportFolderName => Path.GetFileName(_folders.BiomesToImport);

    /// <summary>absolute path to the workspace's imports folder.</summary>
    public string ImportFolderPath => _folders.BiomesToImport;

    /// <summary>the quick start guide (from 'get started').</summary>
    [RelayCommand]
    private Task QuickStartAsync() => _dialogs.ShowQuickStartAsync();

    /// <summary>opens the imports folder in explorer.</summary>
    [RelayCommand]
    private void OpenImportFolder()
    {
        Directory.CreateDirectory(_folders.BiomesToImport);
        _dialogs.OpenInSystem(_folders.BiomesToImport);
    }

    private bool ImportIdle => !IsImporting;

    /// <summary>requests a bulk import and update. the main window coordinates the workflow through export.</summary>
    public event Func<Task>? UpdateSeveralModsRequested;

    [RelayCommand(CanExecute = nameof(ImportIdle))]
    private Task UpdateSeveralModsAsync() => WithImportLockAsync(() => UpdateSeveralModsRequested?.Invoke() ?? Task.CompletedTask);

    [RelayCommand(CanExecute = nameof(ImportIdle))]
    private Task ChooseFoldersAsync() => WithImportLockAsync(() => RunImportAsync(alwaysReview: true));

    [RelayCommand(CanExecute = nameof(ImportIdle))]
    private Task ImportAsync() => WithImportLockAsync(() => RunImportAsync(alwaysReview: false));

    private async Task WithImportLockAsync(Func<Task> action)
    {
        IsImporting = true;
        try
        {
            await action();
        }
        finally
        {
            IsImporting = false;
        }
    }

    private async Task RunImportAsync(bool alwaysReview)
    {
        string folder = _folders.BiomesToImport;
        ImportPlan? plan = await ImportFolderChecks.ChooseAsync(folder, _dialogs, _status, "import", alwaysReview);
        if (plan is null || !await ConfirmReplaceAsync())
        {
            return;
        }

        // ask for the source game version on each import.
        if (await _dialogs.AskGameVersionAsync() is not { } version)
        {
            _status.Show("Nothing imported.");
            return;
        }

        try
        {
            Log.Info($"Importing '{folder}' ({version}).");
            // read files off the ui thread.
            using var source = await ImportFolderChecks.PrepareAsync(plan, _settings.Settings.MbinCompilerVersion, _dialogs, _status);
            if (source is null)
            {
                return;
            }
            ImportResult result;
            using (var progress = new ImportStatus<ImportProgress>(_status, p => $"Importing ({p.Done}/{p.Total}): {p.Description}"))
            {
                result = await Task.Run(() => BiomeFolderImport.Import(source.Folder, version, progress));
            }
            if (result.Biomes.Count == 0 && result.Spawner.PlanetTypes.Count == 0 && result.Spawner.SubBiomes.Count == 0)
            {
                _status.ShowError("No biomes or planet placements found. Your project is unchanged.");
                return;
            }

            _project.Biomes.Clear();
            _project.Biomes.AddRange(result.Biomes);
            _project.Spawner = result.Spawner;
            int removed = await OfferToRemoveSpecialObjectBiomesAsync(result);
            _history.Clear(); // clear undo history when the import replaces the project.
            Biomes.SearchText = "";
            Biomes.Show(_project.Biomes.FirstOrDefault());
            Log.Info($"Imported {result.Biomes.Count} biomes ({removed} removed), {result.Spawner.PlanetTypes.Count} planet types.");
            await ReportImportedAsync(result, removed);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or FormatException or InvalidDataException)
        {
            Log.Error($"Importing '{folder}' ({version}) failed.", e);
            _status.ShowError($"Import failed: {e.Message} Are these files from the chosen game version? (details in plumgen.log)");
        }
    }

    // ask before replacing an existing project. false cancels the import.
    private async Task<bool> ConfirmReplaceAsync()
    {
        bool hasWork = _project.Biomes.Count > 0 || _project.Spawner.PlanetTypes.Count > 0 || _project.Spawner.SubBiomes.Count > 0;
        if (!hasWork || await _dialogs.ConfirmAsync(
            "Replace Current Work?",
            "Importing replaces all biomes and planet settings in this project. You can’t undo an import.\n\n" +
            "To merge projects, choose No and export this mod first. Copy its folders into Imports " +
            "alongside the other mod, then import both together.\n\nReplace the current project?"))
        {
            return true;
        }
        _status.Show("Nothing imported.");
        return false;
    }

    // removes objects and vfx entries that would break special props such as word stones on export. returns the
    // number removed.
    private async Task<int> OfferToRemoveSpecialObjectBiomesAsync(ImportResult result)
    {
        List<Biome> special = result.SpecialObjectBiomes.ToList();
        if (special.Count == 0 || !await _dialogs.ConfirmAsync(
                "Remove Special Object Files?",
                $"{special.Count:N0} of {result.Biomes.Count:N0} biomes are in an OBJECTS folder or have VFX names. " +
                "Some mods put ordinary biomes here too. Exporting special objects can prevent interactions with things like word stones.\n\n" +
                $"Removing these entries would leave {result.Biomes.Count - special.Count:N0} biomes in the editor. Your original files stay intact.",
                $"Remove {special.Count:N0}", "Keep all"))
        {
            return 0;
        }
        _project.Biomes.RemoveAll(special.ToHashSet().Contains);
        return special.Count;
    }

    private async Task ReportImportedAsync(ImportResult result, int removed)
    {
        int count = _project.Biomes.Count;
        string message = $"Imported {count} {(count == 1 ? "biome" : "biomes")}." +
            (removed > 0 ? $" Excluded {removed} special object {(removed == 1 ? "file" : "files")}." : "");
        if (!result.HasOutdatedPlanetTypes)
        {
            _status.Show(message);
            return;
        }
        _status.ShowError($"{message} Update the planet types before exporting.");
        await _dialogs.TellAsync(
            "Import Finished, With a Warning",
            $"BIOMEFILENAMES lists {result.Spawner.PlanetTypes.Count} planet types, but the current game needs {ImportResult.CurrentPlanetTypeCount}. " +
            "Exporting this list would cause a crash.\n\nIn Spawner, choose Reset to Vanilla, then assign your biomes to planet types again.\n\n" +
            "To merge the lists instead, place an up-to-date BIOMEFILENAMES file at the top level of Imports and repeat the import.");
    }
}
