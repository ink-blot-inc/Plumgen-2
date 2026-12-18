using System.Collections.ObjectModel;
using Avalonia.Controls.Selection;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Plumgen.App.Dialogs;
using Plumgen.App.Shell;
using Plumgen.Core;
using Plumgen.Core.Editing;
using Plumgen.Core.Planets;
using Plumgen.GameFiles;
using Plumgen.GameFiles.GameData;

namespace Plumgen.App.PlaceOnPlanets;

/// <summary>spawner selection restored by undo and redo.</summary>
public sealed record SpawnerSelection(int? SubBiome, int? TileType, int? Universal, int? WeightPlanet);

/// <summary>
/// edits planet and tile assignments, starting planets and sub-biome weights. each change to the project's planet
/// settings creates one undo step.
/// </summary>
public sealed partial class PlaceOnPlanetsViewModel : ViewModelBase
{
    /// <summary>how to place a biome (shown until the pointer is over something with its own help).</summary>
    public const string HowTo =
        "Start with Auto-Place to match biomes to planet types.\n\n" +
        "For manual placement, select biomes on the left, pick a planet type and a tile row (usually Base 1), then click Add →.\n\n" +
        "Every planet tile row needs a biome. Select biomes and use Fill empty rows to cover any gaps.";

    private readonly Project _project;
    private readonly StatusBarViewModel _status;
    private readonly IDialogService _dialogs;
    private readonly UndoHistory<SpawnerSelection> _history = new();
    private bool _showing;

    public PlaceOnPlanetsViewModel(Project project, StatusBarViewModel status, IDialogService dialogs)
    {
        _project = project;
        _status = status;
        _dialogs = dialogs;
        _history.Changed += OnHistoryChanged;
    }

    private SpawnerSettings Spawner => _project.Spawner;

    // the lists

    /// <summary>'your biomes': the biomes from step 1.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<BiomeChoice> Biomes { get; private set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasUnplaced))]
    public partial int UnplacedCount { get; private set; }

    public bool HasUnplaced => UnplacedCount > 0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasEmptyRows))]
    public partial int EmptyRowCount { get; private set; }

    public bool HasEmptyRows => EmptyRowCount > 0;

    public string PlacementSummary => Biomes.Count == 0
        ? "Add biomes in step 1 to place them here."
        : $"{Biomes.Count - UnplacedCount} of {Biomes.Count} placed";

    /// <summary>'sub-biome tile types': one entry per planet type's sub-biome file.</summary>
    public ObservableCollection<SubBiomeChoice> SubBiomes { get; } = [];

    [ObservableProperty]
    public partial SubBiomeChoice? SelectedSubBiome { get; set; }

    /// <summary>the selected sub-biome's tile type rows ('base 1', ...).</summary>
    public ObservableCollection<TileTypeChoice> TileTypes { get; } = [];

    [ObservableProperty]
    public partial TileTypeChoice? SelectedTileType { get; set; }

    [ObservableProperty]
    public partial bool AllowDuplicates { get; set; }

    /// <summary>the biome files that can spawn on the selected tile type.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<string> TileTypeFiles { get; private set; } = [];

    public SelectionModel<string> TileFileSelection { get; } = new() { SingleSelect = false };

    /// <summary>'universal tile types': tile types on every planet (caves, underwater...).</summary>
    public ObservableCollection<TileTypeChoice> UniversalTileTypes { get; } = [];

    [ObservableProperty]
    public partial TileTypeChoice? SelectedUniversal { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<string> UniversalFiles { get; private set; } = [];

    [ObservableProperty]
    public partial int SelectedUniversalFileIndex { get; set; } = -1;

    public ObservableCollection<string> StartPlanets { get; } = [];

    [ObservableProperty]
    public partial string? SelectedStartPlanet { get; set; }

    /// <summary>view only (edited in the game's biomefilenames file).</summary>
    public ObservableCollection<string> PurpleMoons { get; } = [];

    /// <summary>view only.</summary>
    public ObservableCollection<string> GiantPlanets { get; } = [];

    /// <summary>'biome files list + weights': the planet types (lush, toxic...).</summary>
    public ObservableCollection<string> WeightPlanets { get; } = [];

    [ObservableProperty]
    public partial string? SelectedWeightPlanet { get; set; }

    public ObservableCollection<WeightChoice> Weights { get; } = [];

    [ObservableProperty]
    public partial WeightChoice? SelectedWeight { get; set; }

    [ObservableProperty]
    public partial string WeightText { get; set; } = "";

    [ObservableProperty]
    public partial string PurpleWeightText { get; set; } = "";

    /// <summary>what the pointer is over (or <see cref="HowTo"/>).</summary>
    [ObservableProperty]
    public partial string HelpText { get; set; } = HowTo;

    public bool HasNoTileType => SelectedTileType is null;

    /// <summary>
    /// reloads biomes and planet settings on entry and after undo or redo. preserves selections that still exist.
    /// </summary>
    public void Show(SpawnerSelection? selection = null)
    {
        selection ??= CurrentSelection();
        _showing = true;
        var selectedBiomes = Biomes.Where(row => row.IsSelected).Select(row => row.Biome).ToHashSet();
        var unplaced = SpawnerReferences.Unplaced(_project).ToHashSet();
        // publish each large list once instead of sending a ui update for every file.
        Biomes = _project.Biomes.Select(biome => new BiomeChoice(biome)
        {
            IsSelected = selectedBiomes.Contains(biome),
            IsUnplaced = unplaced.Contains(biome),
        }).ToArray();
        UnplacedCount = unplaced.Count;
        OnPropertyChanged(nameof(PlacementSummary));
        Replace(SubBiomes, Spawner.SubBiomes.Select(subBiome => new SubBiomeChoice(subBiome)));
        EmptyRowCount = EmptyRows().Count();
        Replace(UniversalTileTypes, Spawner.UniversalTileTypes.Select(row => new TileTypeChoice(row)));
        Replace(StartPlanets, Spawner.ValidStartPlanets);
        Replace(PurpleMoons, Spawner.ValidPurpleMoons);
        Replace(GiantPlanets, Spawner.ValidGiantPlanets);
        Replace(WeightPlanets, Spawner.PlanetTypes.Select(planet => planet.Name));
        _showing = false;

        SelectedSubBiome = At(SubBiomes, selection.SubBiome);
        ShowTileTypes(selection.TileType);
        SelectedUniversal = At(UniversalTileTypes, selection.Universal) ?? UniversalTileTypes.FirstOrDefault();
        SelectedWeightPlanet = At(WeightPlanets, selection.WeightPlanet) ?? WeightPlanets.FirstOrDefault();
        ShowUniversalFiles();
        ShowWeights();
    }

    private SpawnerSelection CurrentSelection() => new(
        IndexOf(SubBiomes, SelectedSubBiome), IndexOf(TileTypes, SelectedTileType), IndexOf(UniversalTileTypes, SelectedUniversal),
        SelectedWeightPlanet is null ? null : WeightPlanets.IndexOf(SelectedWeightPlanet));

    // clear the tile selection when the planet type changes.
    partial void OnSelectedSubBiomeChanged(SubBiomeChoice? value)
    {
        if (!_showing)
        {
            ShowTileTypes(null);
        }
    }

    partial void OnSelectedTileTypeChanged(TileTypeChoice? value)
    {
        TileFileSelection.Clear();
        TileTypeFiles = value?.Row.ObjectFiles.ToArray() ?? [];
        OnPropertyChanged(nameof(HasNoTileType));
    }

    partial void OnSelectedUniversalChanged(TileTypeChoice? value) => ShowUniversalFiles();

    partial void OnSelectedWeightPlanetChanged(string? value) => ShowWeights();

    partial void OnSelectedWeightChanged(WeightChoice? value)
    {
        WeightText = value?.Weight ?? "";
        PurpleWeightText = value?.PurpleWeight ?? "";
    }

    private void ShowTileTypes(int? select)
    {
        Replace(TileTypes, SelectedSubBiome?.SubBiome.TileTypes.Select(row => new TileTypeChoice(row)) ?? []);
        SelectedTileType = At(TileTypes, select);
    }

    private void ShowUniversalFiles()
    {
        SelectedUniversalFileIndex = -1;
        UniversalFiles = SelectedUniversal?.Row.ObjectFiles.ToArray() ?? [];
    }

    private void ShowWeights()
    {
        PlanetType? planet = Spawner.PlanetTypes.FirstOrDefault(p => p.Name == SelectedWeightPlanet);
        Replace(Weights, planet?.SubBiomeFiles.Select((option, index) => new WeightChoice(index, option)) ?? []);
        SelectedWeight = null;
        OnSelectedWeightChanged(null);
    }

    // 'your biomes'

    [RelayCommand]
    private void SelectAll()
    {
        foreach (BiomeChoice row in Biomes)
        {
            row.IsSelected = true;
        }
    }

    [RelayCommand]
    private void DeselectAll()
    {
        foreach (BiomeChoice row in Biomes)
        {
            row.IsSelected = false;
        }
    }

    [RelayCommand]
    private void SelectUnplaced()
    {
        foreach (BiomeChoice row in Biomes)
        {
            row.IsSelected = row.IsUnplaced;
        }
        _status.Show("Choose a tile type, then use Add → to place the selected biomes.");
    }

    private List<Core.Biomes.Biome> SelectedBiomes() => Biomes.Where(row => row.IsSelected).Select(row => row.Biome).ToList();

    /// <summary>assigns biomes to planet types based on their props or names.</summary>
    [RelayCommand]
    private void AutoPlace()
    {
        AutoPlaceResult result = Change("Auto-place biomes by props", () => SpawnerEdits.AutoPlace(Spawner, _project.Biomes, AllowDuplicates), r => r.Added > 0);
        string text = $"Auto-placed {result.Placed} of {_project.Biomes.Count} biomes ({result.Added} new placements).";
        if (!HasUnplaced)
        {
            _status.Show(result.Unplaced.Count == 0 ? text : "All biomes are placed, including those you assigned manually.");
            return;
        }
        string shown = string.Join(", ", Biomes.Where(row => row.IsUnplaced).Take(3)
            .Select(row => row.Name[(row.Name.LastIndexOf('/') + 1)..]));
        if (UnplacedCount > 3)
        {
            shown += $" and {UnplacedCount - 3} more";
        }
        _status.ShowError($"{text} No matching planet type for: {shown}. Use Select unplaced to place them manually.");
    }

    /// <summary>'add all biomes': every biome on the first tile type of every planet type.</summary>
    [RelayCommand]
    private void AddAll()
    {
        int added = Change("Add all biomes to all planet types",
            () => SpawnerEdits.AddAll(Spawner, _project.Biomes, AllowDuplicates), count => count > 0);
        _status.Show(added == 0 ? "No new placements." :
            $"Added {added:N0} {(added == 1 ? "placement" : "placements")} across planet types. Press Ctrl+Z to undo.");
    }

    // sub-biome tile types

    private IEnumerable<TileTypeRow> EmptyRows() =>
        Spawner.SubBiomes.SelectMany(subBiome => subBiome.TileTypes).Where(row => row.ObjectFiles.Count == 0);

    [RelayCommand]
    private async Task FillEmptyRowsAsync()
    {
        var empty = EmptyRows().ToList();
        if (empty.Count == 0)
        {
            return;
        }
        var biomes = SelectedBiomes();
        if (biomes.Count == 0)
        {
            _status.ShowError("Select the biomes you want to use for empty rows in Your Biomes.");
            return;
        }
        string selection = biomes.Count == 1 ? $"‘{biomes[0].Name}’" : $"all {biomes.Count} selected biomes";
        string target = empty.Count == 1 ? "the empty tile row" : $"all {empty.Count} empty tile rows";
        if (!await _dialogs.ConfirmAsync("Fill empty tile rows?",
            $"Add {selection} to {target} across planet types?\n\nThese biomes may appear on many different planets. " +
            "Rows that already have biomes and universal tile types will stay as they are. Press Ctrl+Z to undo.",
            "Fill empty rows", "Cancel"))
        {
            return;
        }
        var selected = biomes.Select(biome => SpawnerReferences.PathOf(biome.Name).Replace('\\', '/'));
        var paths = (AllowDuplicates ? selected : selected.Distinct(StringComparer.Ordinal)).ToArray();
        Change("Fill empty tile rows", () =>
        {
            foreach (TileTypeRow row in empty)
            {
                row.ObjectFiles.AddRange(paths);
            }
        });
        _status.Show($"Filled {target}. Press Ctrl+Z to undo.");
    }

    [RelayCommand]
    private void AddToTileType()
    {
        if (SelectedSubBiome is not { } subBiome || SelectedTileType is not { } tileType)
        {
            _status.ShowError("First click a tile type row (e.g. 'Base 1') under 'Sub-Biome Tile Types'.");
            return;
        }
        if (SelectedBiomes() is not { Count: > 0 } biomes)
        {
            _status.ShowError("Select one or more biomes in 'Your Biomes' (left) first.");
            return;
        }
        string where = $"{subBiome.ShortName} > {tileType.Label}";
        int added = Change($"Add biomes to {where}", () => SpawnerEdits.AddBiomes(tileType.Row, biomes, AllowDuplicates), count => count > 0);
        _status.Show($"Added {added} {(added == 1 ? "biome" : "biomes")} to {where}." + (added < biomes.Count ? $" ({biomes.Count - added} already there.)" : ""));
    }

    [RelayCommand]
    private void RemoveFromTileType()
    {
        if (SelectedTileType is not { } tileType)
        {
            _status.ShowError("First click a tile type row (e.g. 'Base 1') under 'Sub-Biome Tile Types'.");
            return;
        }
        // imported rows can contain the same path more than once. delete only the selected occurrences.
        var selected = TileFileSelection.SelectedIndexes.ToHashSet();
        if (selected.Count == 0)
        {
            _status.ShowError("Select one or more biomes in list III first.");
            return;
        }
        int index = 0;
        int removed = Change("Remove biome placements", () => tileType.Row.ObjectFiles.RemoveAll(_ => selected.Contains(index++)),
            count => count > 0);
        string placements = removed == 1 ? "placement" : "placements";
        _status.Show($"Removed {removed} {placements} from {tileType.Label}. Press Ctrl+Z to undo.");
    }

    // universal tile types

    [RelayCommand]
    private void AddToUniversal()
    {
        if (SelectedBiomes() is not { Count: > 0 } biomes)
        {
            _status.ShowError("Select one or more biomes in 'Your Biomes' (left) first.");
            return;
        }
        if (SelectedUniversal is not { } tileType)
        {
            _status.ShowError("Pick a Universal Tile Types tab first.");
            return;
        }
        int added = Change("Add biomes to universal tile type", () => SpawnerEdits.AddBiomes(tileType.Row, biomes, AllowDuplicates), count => count > 0);
        _status.Show($"Added {added} {(added == 1 ? "biome" : "biomes")} to the universal tile type '{tileType.Label}'." + (added < biomes.Count ? $" ({biomes.Count - added} already there.)" : ""));
    }

    [RelayCommand]
    private void RemoveFromUniversal()
    {
        int index = SelectedUniversalFileIndex;
        if (SelectedUniversal is not { } tileType || index < 0 || index >= tileType.Row.ObjectFiles.Count)
        {
            _status.ShowError("Click the biome you want to remove in the Universal Tile Types list first.");
            return;
        }
        Change("Remove biome from universal tile type", () => tileType.Row.ObjectFiles.RemoveAt(index));
        _status.Show("Removed the biome from the universal tile type.");
    }

    [RelayCommand]
    private async Task NewTileTypeAsync()
    {
        string? text = await _dialogs.AskTextAsync(new TextQuestion("New Universal Tile Type",
            "Type: <tile type><number> <weight>\n\nExample: Cave3 0.5\n" +
            "  Cave = the tile type: Base, Cave, Underwater or Mountain (Base = normal ground)\n" +
            "  3 = any number, so the name is unique\n" +
            "  0.5 = weight (how likely it is to spawn), e.g. 0.33 or 1\n\n" +
            "Spelling must be exact: a typo crashes the game.\nUnderwater props also need MinHeight -128.", "Add Tile Type"));
        if (text is null)
        {
            return;
        }
        if (SpawnerEdits.ParseTileType(text.Trim()) is not { } row)
        {
            await _dialogs.TellAsync("Invalid Tile Type", $"'{text}' isn't in the right format.\n\nUse a name with a number, a space, then a weight, e.g.:\n  Base2 1\n  Underwater4 0.25\n  Mountain3 0.7");
            return;
        }
        if (Spawner.UniversalTileTypes.Any(existing => existing.Name.Equals(row.Name, StringComparison.OrdinalIgnoreCase)))
        {
            await _dialogs.TellAsync("Tile Type Exists", $"There's a universal tile type '{row.Name}' already. Use another number, e.g. '{row.Name}1'.");
            return;
        }
        Change($"New tile type {row.Name}", () => Spawner.UniversalTileTypes.Add(row));
        SelectedUniversal = UniversalTileTypes[^1];
        _status.Show($"Added universal tile type '{text.Trim()}'. Select biomes and click 'Add →' to fill it.");
    }

    [RelayCommand]
    private void DeleteTileType()
    {
        if (SelectedUniversal is not { } tileType)
        {
            _status.ShowError("Pick the Universal Tile Types tab you want to delete first.");
            return;
        }
        Change($"Delete tile type {tileType.Label}", () => Spawner.UniversalTileTypes.Remove(tileType.Row));
        _status.Show($"Deleted universal tile type '{tileType.Label}'. The game requires the original tile types. Press Ctrl+Z to undo.");
    }

    // start planets

    [RelayCommand]
    private async Task AddStartPlanetAsync()
    {
        var planetTypes = Spawner.PlanetTypes.Select(planet => planet.Name).ToList();
        string? name = await _dialogs.AskTextAsync(new TextQuestion("Add Start Planet",
            "Planet type a new save can start on.\n\nMust exactly match one of the 'Biome Files List + Weights' planet types:\n" +
            string.Join(", ", planetTypes) + "\n\nA misspelled name crashes the game.", "Add"));
        if (name is null)
        {
            return;
        }
        name = name.Trim();
        if (!SpawnerEdits.IsPlanetTypeName(name))
        {
            await _dialogs.TellAsync("Invalid Name", "Planet type names contain only letters, e.g. Lush.");
            return;
        }
        if (planetTypes.Count > 0 && !planetTypes.Contains(name) && !await _dialogs.ConfirmAsync("Unknown Planet Type",
                $"'{name}' doesn't match any 'Biome Files List + Weights' planet type:\n\n{string.Join(", ", planetTypes)}\n\nA wrong name crashes the game. Add it anyway?"))
        {
            return;
        }
        Change($"Add start planet {name}", () => Spawner.ValidStartPlanets.Add(name));
        _status.Show($"Added start planet '{name}'.");
    }

    [RelayCommand]
    private void RemoveStartPlanet()
    {
        if (SelectedStartPlanet is not { } name)
        {
            _status.ShowError("Click the start planet you want to remove first.");
            return;
        }
        int index = StartPlanets.IndexOf(name);
        Change($"Remove start planet {name}", () => Spawner.ValidStartPlanets.RemoveAt(index));
        _status.Show($"Removed start planet '{name}'.");
    }

    // weights

    [RelayCommand]
    private void SaveWeight() => SaveWeight(purple: false);

    [RelayCommand]
    private void SavePurpleWeight() => SaveWeight(purple: true);

    private void SaveWeight(bool purple)
    {
        if (SelectedWeight is not { } row || Spawner.PlanetTypes.FirstOrDefault(p => p.Name == SelectedWeightPlanet) is not { } planet)
        {
            _status.ShowError("Click a file in 'Biome Files List + Weights' first, then edit its weight.");
            return;
        }
        string text = (purple ? PurpleWeightText : WeightText).Trim();
        if (SpawnerEdits.ParseWeight(text) is not { } weight)
        {
            _status.ShowError("A weight must be a number of 0 or more, e.g. 0.16 or 1.");
            return;
        }
        int index = row.Index;
        Change(purple ? "Change purple-system weight" : "Change weight", () =>
            planet.SubBiomeFiles[index] = purple ? row.Option with { PurpleSystemWeight = weight } : row.Option with { Weight = weight });
        SelectedWeight = Weights[index];
        _status.Show($"Saved {(purple ? "purple-system weight" : "weight")} {Core.Common.PythonText.FormatG(weight)} for {row.Option.Filename}.");
    }

    // vanilla settings

    /// <summary>'reset to vanilla' (keeps the biomes).</summary>
    [RelayCommand]
    private void ResetToVanilla()
    {
        SpawnerSettings vanilla;
        try
        {
            vanilla = VanillaSpawner.Load();
        }
        catch (IOException e)
        {
            Log.Error("Loading the vanilla planet settings failed.", e);
            _status.ShowError(e.Message);
            return;
        }
        Change("Reset planet settings to vanilla", () => SpawnerEdits.ReplaceAll(Spawner, vanilla));
        _status.Show("Restored the default planet settings. Place your biomes again. Press Ctrl+Z to undo the reset.");
    }

    // moving between steps

    /// <summary>requests the previous step (-1) or the next step (+1).</summary>
    public event Action<int>? StepRequested;

    [RelayCommand]
    private void Back() => StepRequested?.Invoke(-1);

    [RelayCommand]
    private void Next() => StepRequested?.Invoke(+1);

    /// <summary>
    /// fills missing planet settings from vanilla data. ask first if the project already has some settings.
    /// cancellation keeps the editor on step 1.
    /// </summary>
    public async Task<bool> FillMissingAsync()
    {
        IReadOnlyList<string> missing = SpawnerEdits.Missing(Spawner);
        if (missing.Count == 0)
        {
            return true;
        }
        int? answer = 0;
        if (missing.Count < 3)
        {
            answer = (await _dialogs.AskAsync(new Question("Fill In Missing Planet Settings?",
                $"Missing planet settings: {string.Join(", ", missing)}\n\nUse the game defaults for the missing settings or reset all planet settings. Both options preserve your biome list.",
                ["Fill In What's Missing", "Reset ALL to Vanilla", "Cancel"]))).Button;
            if (answer is null or 2)
            {
                return false;
            }
        }
        SpawnerSettings vanilla;
        try
        {
            vanilla = VanillaSpawner.Load();
        }
        catch (IOException e)
        {
            Log.Error("Loading the vanilla planet settings failed.", e);
            _status.ShowError(e.Message);
            return false;
        }
        if (answer == 0)
        {
            SpawnerEdits.FillMissing(Spawner, vanilla);
        }
        else
        {
            SpawnerEdits.ReplaceAll(Spawner, vanilla);
        }
        return true;
    }

    // undo

    [RelayCommand(CanExecute = nameof(CanUndo))]
    private void Undo() => ShowUndone(_history.Undo(), "Undid");

    [RelayCommand(CanExecute = nameof(CanRedo))]
    private void Redo() => ShowUndone(_history.Redo(), "Redid");

    public bool CanUndo => _history.CanUndo;

    public bool CanRedo => _history.CanRedo;

    public string UndoLabel => $"↶ Undo: {_history.NextUndo}";

    public string RedoLabel => $"↷ Redo: {_history.NextRedo}";

    /// <summary>clears undo history after replacing the planet settings.</summary>
    public void ClearHistory() => _history.Clear();

    private void ShowUndone(UndoStep<SpawnerSelection>? step, string done)
    {
        if (step is not null)
        {
            Show(step.Selection);
            _status.Show($"{done}: {step.Description}.");
        }
    }

    private void OnHistoryChanged()
    {
        OnPropertyChanged(nameof(CanUndo));
        OnPropertyChanged(nameof(CanRedo));
        OnPropertyChanged(nameof(UndoLabel));
        OnPropertyChanged(nameof(RedoLabel));
        UndoCommand.NotifyCanExecuteChanged();
        RedoCommand.NotifyCanExecuteChanged();
    }

    // snapshot planet settings before editing. record an undo step only if the settings changed.
    private T Change<T>(string description, Func<T> change, Func<T, bool>? changedAnything = null)
    {
        SpawnerSelection selection = CurrentSelection();
        ProjectSnapshot before = ProjectSnapshot.Take(_project, [], withSpawner: true);
        T result = change();
        if (changedAnything?.Invoke(result) ?? true)
        {
            _history.Push(description, before, selection);
        }
        Show(selection);
        return result;
    }

    private void Change(string description, Action change) => Change(description, () =>
    {
        change();
        return true;
    });

    // helpers

    private static void Replace<T>(ObservableCollection<T> list, IEnumerable<T> items)
    {
        list.Clear();
        foreach (T item in items.ToList())
        {
            list.Add(item);
        }
    }

    private static T? At<T>(IList<T> list, int? index) where T : class =>
        index is int i && i >= 0 && i < list.Count ? list[i] : null;

    private static int? IndexOf<T>(IList<T> list, T? item) where T : class =>
        item is null ? null : list.IndexOf(item) is var index and >= 0 ? index : null;
}
