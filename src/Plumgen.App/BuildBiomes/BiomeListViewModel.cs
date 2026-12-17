using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Plumgen.App.Dialogs;
using Plumgen.App.Shell;
using Plumgen.Core;
using Plumgen.Core.Biomes;
using Plumgen.Core.Editing;
using Plumgen.Core.Planets;

namespace Plumgen.App.BuildBiomes;

/// <summary>text fields targeted by keyboard shortcuts in the biome list.</summary>
public enum BiomeListBox
{
    Search,
    Rename,
}

/// <summary>manages biome selection, filtering, renaming, deletion and duplication.</summary>
public sealed partial class BiomeListViewModel : ViewModelBase
{
    private readonly Project _project;
    private readonly StatusBarViewModel _status;
    private readonly IDialogService _dialogs;
    private readonly EditHistory _history;
    private readonly Action<Biome?> _selected;
    private readonly Action<Biome, string> _searchMatchFound;
    private Func<Biome, Core.Preview.RatingLevel?> _rate = _ => null;
    private bool _filling;
    private bool? _renameInSpawnerChoice; // set by “don't ask again”.

    /// <param name="selected">reports the new selection, or null when cleared.</param>
    /// <param name="searchMatchFound">receives the matching biome and search text on find next.</param>
    public BiomeListViewModel(Project project, StatusBarViewModel status, IDialogService dialogs, EditHistory history,
        Action<Biome?> selected, Action<Biome, string> searchMatchFound)
    {
        _history = history;
        _project = project;
        _status = status;
        _dialogs = dialogs;
        _selected = selected;
        _searchMatchFound = searchMatchFound;
    }

    /// <summary>matching biomes plus the current selection, even if it falls outside the filter.</summary>
    public ObservableCollection<BiomeRow> Rows { get; } = [];

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RenameCommand), nameof(DeleteCommand), nameof(DuplicateCommand))]
    public partial BiomeRow? SelectedRow { get; set; }

    public bool HasBiomes => _project.Biomes.Count > 0;

    public Biome? SelectedBiome => SelectedRow?.Biome;

    partial void OnSelectedRowChanged(BiomeRow? value)
    {
        RenameText = value?.Name ?? "";
        if (!_filling)
        {
            _selected(value?.Biome);
        }
    }

    /// <summary>
    /// refreshes the filtered list and selects <paramref name="select"/>. only a change of biome resets the prop
    /// selection.
    /// </summary>
    public void Show(Biome? select)
    {
        Biome? before = SelectedBiome;
        string search = SearchText.Trim();
        _filling = true;
        try
        {
            Rows.Clear();
            foreach (Biome biome in _project.Biomes)
            {
                bool matches = search.Length == 0 || biome.HasModelContaining(search);
                if (matches || biome == select)
                {
                    Rows.Add(new BiomeRow(biome, isDimmed: !matches, _rate));
                }
            }
            SelectedRow = Rows.FirstOrDefault(row => row.Biome == select);
        }
        finally
        {
            _filling = false;
        }
        OnPropertyChanged(nameof(HasBiomes));
        if (SelectedBiome != before)
        {
            _selected(SelectedBiome);
        }
    }

    /// <summary>raised after renaming, with the current selection preserved.</summary>
    public event Action? Renamed;

    /// <summary>refreshes biome colours using the supplied rating function. pass null to disable colouring.</summary>
    public void ColourBy(Func<Biome, Core.Preview.RatingLevel?> rate)
    {
        _rate = rate;
        Show(SelectedBiome);
    }

    /// <summary>updates the prop count and rating for <paramref name="biome"/>.</summary>
    public void Refresh(Biome biome) => Rows.FirstOrDefault(row => row.Biome == biome)?.Refresh();

    // keyboard shortcuts

    /// <summary>requests focus for the rename or search field. the view handles keyboard focus.</summary>
    public event Action<BiomeListBox>? FocusRequested;

    /// <summary>f2 selects the current name for editing.</summary>
    [RelayCommand]
    private void StartRename()
    {
        if (SelectedBiome is null)
        {
            _status.ShowError("Select a biome first, then press F2 to rename it.");
            return;
        }
        FocusRequested?.Invoke(BiomeListBox.Rename);
    }

    /// <summary>ctrl+f focuses the search field.</summary>
    [RelayCommand]
    private void StartSearch() => FocusRequested?.Invoke(BiomeListBox.Search);

    // search

    /// <summary>filters biomes by substring matches in prop model paths.</summary>
    [ObservableProperty]
    public partial string SearchText { get; set; } = "";

    partial void OnSearchTextChanged(string value)
    {
        Show(SelectedBiome);
        string search = value.Trim();
        if (search.Length > 0)
        {
            int matches = _project.Biomes.Count(biome => biome.HasModelContaining(search));
            _status.Show($"Found '{search}' in {matches} of {_project.Biomes.Count} biomes." +
                (matches > 0 ? " Press Enter for the next match." : ""));
        }
    }

    /// <summary>enter advances to the next biome with a matching prop.</summary>
    [RelayCommand]
    private void NextMatch()
    {
        string search = SearchText.Trim();
        List<Biome> biomes = _project.Biomes;
        if (search.Length == 0 || biomes.Count == 0)
        {
            return;
        }
        int start = SelectedBiome is null ? -1 : biomes.IndexOf(SelectedBiome);
        for (int step = 1; step <= biomes.Count; step++)
        {
            Biome biome = biomes[(start + step) % biomes.Count];
            if (biome.HasModelContaining(search))
            {
                Show(biome);
                _searchMatchFound(biome, search);
                _status.Show($"'{search}' in {biome.Name}. Press Enter for the next match.");
                return;
            }
        }
        _status.Show($"No biome has a prop with '{search}'.");
    }

    // rename, delete and duplicate

    /// <summary>editable name of the selected biome.</summary>
    [ObservableProperty]
    public partial string RenameText { get; set; } = "";

    private bool HasSelection => SelectedRow is not null;

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private async Task RenameAsync()
    {
        if (SelectedBiome is not { } biome)
        {
            return;
        }
        string typed = RenameText.Trim(); // capture the name before refreshing the selection resets the field.
        string newName = BiomeNames.Clean(typed);
        if (newName.Length == 0)
        {
            _status.ShowError("Type the new name in the box above the biome list first.");
            return;
        }
        if (newName == biome.Name)
        {
            _status.Show("That's already the biome's name.");
            return;
        }
        // names that differ only by case or by spaces versus underscores can resolve to the same game file.
        string newPath = SpawnerReferences.PathOf(newName);
        if (_project.Biomes.Any(other => other != biome && SpawnerReferences.PathOf(other.Name) == newPath))
        {
            _status.ShowError($"Another biome is already called '{newName}' (or a name that makes the same file). Biome names are also file paths, so each must be unique.");
            return;
        }

        string oldName = biome.Name;
        bool? alsoInSpawner = await AskRenameInSpawnerAsync(oldName, newName);
        if (alsoInSpawner is null)
        {
            _status.Show("Rename cancelled.");
            return;
        }
        UndoPoint before = _history.Before(biome, withPlanetSettings: alsoInSpawner == true);
        if (alsoInSpawner == true)
        {
            SpawnerReferences.Rename(_project.Spawner, SpawnerReferences.PathOf(oldName), newPath);
        }
        biome.Name = newName;
        _history.Done("Rename biome", before);
        Show(biome);
        Renamed?.Invoke();

        string where = alsoInSpawner == true ? " (also in the Biome Spawner)" : "";
        if (newName != typed)
        {
            _status.Show($"Renamed to '{newName}'{where} (removed characters that aren't allowed: only letters, numbers, spaces and _ - / \\ ).");
        }
        else
        {
            _status.Show($"Renamed to '{newName}'{where}.");
        }
    }

    // spawner stores references by name. if the biome has placements, ask whether to update them too. true updates
    // both, false renames only in the editor, and null cancels.
    private async Task<bool?> AskRenameInSpawnerAsync(string oldName, string newName)
    {
        (int subBiomes, int universal) = SpawnerReferences.Count(_project.Spawner, SpawnerReferences.PathOf(oldName));
        if (subBiomes + universal == 0)
        {
            return false;
        }
        if (_renameInSpawnerChoice is { } remembered)
        {
            return remembered;
        }

        var places = new List<string>();
        if (subBiomes > 0)
        {
            places.Add($"Sub-Biome Tile Types: {Times(subBiomes)}");
        }
        if (universal > 0)
        {
            places.Add($"Universal Tile Types: {Times(universal)}");
        }
        Answer answer = await _dialogs.AskAsync(new Question(
            "Rename in Biome Spawner Too?",
            $"'{oldName}' is used in the Biome Spawner (step 2):\n    {string.Join("\n    ", places)}\n\n" +
            $"Rename it there too, to '{newName}'?\n\n" +
            "If you rename it only here, update the old name in Spawner before exporting.",
            ["Rename Everywhere", "Only Rename Here"],
            "Use this choice for all renames until I close PLUMGEN"));
        bool? choice = answer.Button switch { 0 => true, 1 => false, _ => null };
        if (choice is not null && answer.IsChecked)
        {
            _renameInSpawnerChoice = choice;
        }
        return choice;
    }

    /// <summary>replaces the previous auto-generated suffix with the biome's two highest-ranked tags.</summary>
    [RelayCommand]
    private void AutoRename() => RenameAll("Auto-rename all biomes", biome => BiomeTags.ShortName(biome),
        "Renamed {0} using prop tags. If other mod files refer to the original names, press Ctrl+Z.");

    /// <summary>truncates each name at the first underscore. undo restores the exact previous names.</summary>
    [RelayCommand]
    private void ResetRenames() => RenameAll("Reset auto-renames", biome => BiomeTags.CutAtFirstUnderscore(biome.Name),
        "Removed the first underscore and everything after it from {0}. Press Ctrl+Z to undo.");

    // renames biomes and updates their placements in one undo step. skip names that would overwrite another biome's
    // file.
    private void RenameAll(string undoDescription, Func<Biome, string> newName, string message)
    {
        if (_project.Biomes.Count == 0)
        {
            _status.ShowError("There are no biomes to rename yet.");
            return;
        }
        UndoPoint before = _history.Before(_project.Biomes, withPlanetSettings: true);
        var newNames = _project.Biomes.ToDictionary(biome => biome, newName);
        var spawnerRenames = new Dictionary<string, string>(StringComparer.Ordinal);
        var usedFiles = new HashSet<string>(StringComparer.Ordinal);
        int renamed = 0;
        int kept = 0;
        foreach (Biome biome in _project.Biomes)
        {
            string name = newNames[biome].Length > 0 ? newNames[biome] : biome.Name;
            if (!usedFiles.Add(SpawnerReferences.PathOf(name)))
            {
                kept++;
                usedFiles.Add(SpawnerReferences.PathOf(biome.Name));
                continue;
            }
            if (name != biome.Name)
            {
                renamed++;
                spawnerRenames[SpawnerReferences.PathOf(biome.Name)] = SpawnerReferences.PathOf(name);
            }
            biome.Name = name;
        }
        int spawnerPlaces = SpawnerReferences.RenameMany(_project.Spawner, spawnerRenames);
        _history.Done(undoDescription, before);
        Show(SelectedBiome); // rebuild rows to display the new names.
        Renamed?.Invoke();
        string keptText = kept > 0 ? $" Skipped {kept} duplicate {(kept == 1 ? "name" : "names")}." : "";
        string spawnerText = spawnerPlaces > 0 ? $" Updated {spawnerPlaces} Spawner {(spawnerPlaces == 1 ? "reference" : "references")}." : "";
        _status.Show(string.Format(System.Globalization.CultureInfo.InvariantCulture, message, $"{renamed} {(renamed == 1 ? "biome" : "biomes")}") + spawnerText + keptText);
    }

    private static string Times(int count) => count == 1 ? "1 time" : $"{count} times";

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private void Delete()
    {
        if (SelectedBiome is not { } biome)
        {
            return;
        }
        UndoPoint before = _history.Before([]);
        _project.Biomes.Remove(biome);
        _history.Done("Delete biome", before);
        Show(null);
        _status.Show($"Deleted '{biome.Name}'.");
    }

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private void Duplicate()
    {
        if (SelectedBiome is not { } biome)
        {
            return;
        }
        Biome copy = biome.Copy(BiomeNames.CopyName(biome.Name, _project.Biomes.Select(other => other.Name)));
        UndoPoint before = _history.Before([]);
        _project.Biomes.Add(copy);
        _history.Done("Duplicate biome", before);
        Show(copy);
        _status.Show($"Duplicated as '{copy.Name}' (selected).");
    }
}
