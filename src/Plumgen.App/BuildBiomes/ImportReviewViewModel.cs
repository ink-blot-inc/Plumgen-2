using Avalonia;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Plumgen.GameFiles.Import;

namespace Plumgen.App.BuildBiomes;

/// <summary>one review for the whole batch. searching and collapsing folders only change the view.</summary>
public sealed partial class ImportReviewViewModel : ViewModelBase
{
    public IReadOnlyList<ImportModChoice> Mods { get; }

    [ObservableProperty]
    public partial ImportModChoice Current { get; set; }

    [ObservableProperty]
    public partial string? Search { get; set; } = "";

    private string Query => Search?.Trim() ?? "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NoMatches))]
    public partial IReadOnlyList<ImportFolderChoice> Rows { get; private set; } = [];

    public bool NoMatches => Rows.Count == 0 && Current.Mod.Problem is null;
    public int Count => Mods.Sum(m => m.Count);
    public bool CanContinue => Count is > 0 and <= ImportPlan.MaxSelectedFiles;
    public string Summary
    {
        get
        {
            int selected = Mods.Count(m => m.Count > 0);
            string files = Count == 1 ? "1 file" : $"{Count:N0} files";
            return Count > ImportPlan.MaxSelectedFiles ? $"{files} selected. Choose up to {ImportPlan.MaxSelectedFiles:N0} at a time."
                : $"{files} selected   ·   {selected} of {Mods.Count} {(Mods.Count == 1 ? "mod" : "mods")}" +
                    (selected < Mods.Count ? $"   ·   {Mods.Count - selected} skipped" : "");
        }
    }

    public ImportReviewViewModel(ImportPlan plan)
    {
        Mods = plan.Mods.OrderBy(m => m.Problem is not null).ThenBy(m => m.HasBiomes)
            .Select(m => new ImportModChoice(m)).ToArray();
        Current = Mods[0];
    }

    partial void OnCurrentChanged(ImportModChoice value)
    {
        if (!string.IsNullOrEmpty(Search))
        {
            Search = "";
        }
        else
        {
            RefreshRows();
        }
    }

    partial void OnSearchChanged(string? value) => RefreshRows();

    private void RefreshRows()
    {
        var rows = new List<ImportFolderChoice>();
        string query = Query;
        var visible = Current.Mod.Folders.Where(d => d.Path.Contains(query, StringComparison.OrdinalIgnoreCase));
        if (query.Length > 0)
        {
            foreach (var folder in visible.OrderBy(d => d.Path, StringComparer.OrdinalIgnoreCase))
            {
                rows.Add(new ImportFolderChoice(this, folder.Path, [folder], 0, false));
            }
        }
        else
        {
            // show each recognized root immediately, even if the mod contains unrelated folders at the same depth.
            foreach (var root in visible.GroupBy(d => d.Root, StringComparer.OrdinalIgnoreCase)
                .OrderByDescending(g => g.First().Recommended).ThenBy(g => g.Key is null)
                .ThenBy(g => g.Key, StringComparer.OrdinalIgnoreCase))
            {
                if (root.Key is null)
                {
                    AddChildren("", root.ToArray(), 0);
                }
                else
                {
                    Add(root.Key, root.ToArray(), 0);
                }
            }
        }
        Rows = rows;

        void Add(string path, ImportDirectory[] members, int depth, int start = 0)
        {
            bool expands = members.Any(d => d.Path.Length > path.Length);
            var row = new ImportFolderChoice(this, path, members, depth, expands, path[start..]);
            rows.Add(row);
            if (expands && row.Expanded)
            {
                AddChildren(path, members, depth + 1);
            }
        }

        void AddChildren(string parent, ImportDirectory[] members, int depth)
        {
            int start = parent.Length == 0 ? 0 : parent.Length + 1;
            foreach (var group in members.GroupBy(d => d.Path.Length < start ? "" : d.Path[start..].Split('/')[0],
                         StringComparer.OrdinalIgnoreCase).OrderBy(g => g.Key, StringComparer.OrdinalIgnoreCase))
            {
                ImportDirectory[] files = group.ToArray();
                if (group.Key.Length == 0)
                {
                    rows.Add(new ImportFolderChoice(this, parent, files, depth, false, "Files directly in this folder"));
                    continue;
                }
                // collapse chains such as metadata/simulation/solarsystem into a single line.
                string path = files[0].Path;
                while (files.Any(d => !d.Path.Equals(path, StringComparison.OrdinalIgnoreCase)
                    && !d.Path.StartsWith(path + "/", StringComparison.OrdinalIgnoreCase)))
                {
                    path = path[..path.LastIndexOf('/')];
                }
                Add(path, files, depth, start);
            }
        }
    }

    internal void Toggle(string path)
    {
        if (!Current.Expanded.Add(path))
        {
            Current.Expanded.Remove(path);
        }
        RefreshRows();
    }

    internal void SelectionChanged()
    {
        Current.Refresh();
        foreach (var row in Rows)
        {
            row.Refresh();
        }
        OnPropertyChanged(nameof(Count));
        OnPropertyChanged(nameof(CanContinue));
        OnPropertyChanged(nameof(Summary));
    }

    [RelayCommand]
    private void SelectShown() => SetShown(true);

    [RelayCommand]
    private void ClearShown() => SetShown(false);

    private void SetShown(bool selected)
    {
        string query = Query;
        foreach (var folder in Current.Mod.Folders.Where(d => d.Path.Contains(query, StringComparison.OrdinalIgnoreCase)))
        {
            folder.Selected = selected;
        }
        SelectionChanged();
    }

    [RelayCommand]
    private void RestoreDefaults() => Reset(true);

    [RelayCommand]
    private void ClearAll() => Reset(false);

    private void Reset(bool suggested)
    {
        foreach (var choice in Mods)
        {
            foreach (var folder in choice.Mod.Folders)
            {
                folder.Selected = suggested && folder.Recommended;
            }
            choice.Refresh();
        }
        Search = "";
        SelectionChanged();
    }
}

public sealed class ImportModChoice(ImportMod mod) : ViewModelBase
{
    internal HashSet<string> Expanded { get; } = new(StringComparer.OrdinalIgnoreCase);
    public ImportMod Mod { get; } = mod;
    public int Count => Mod.SelectedCount;
    public bool NeedsChoice { get; } = !mod.HasBiomes;
    public bool Readable => Mod.Problem is null;
    public string Status => !Readable ? "Unavailable" : Count == 0 ?
        NeedsChoice ? "Custom layout · skipped" : "Skipped" : Count == 1 ? "1 file selected" : $"{Count:N0} files selected";
    public string Hint => Mod.Problem ?? (NeedsChoice
        ? (Mod.Folders.Any(d => d.Root is not null)
            ? $"Only asset folders named BIOMES found in {Mod.Name}. "
            : $"No BIOMES folder found in {Mod.Name}. ") +
            "Choose the folders with biome files, or leave them unchecked to skip this mod."
        : "BIOMES folders are selected by default. Expand a folder to choose individual subfolders.");
    internal void Refresh()
    {
        OnPropertyChanged(nameof(Count));
        OnPropertyChanged(nameof(Status));
    }
}

public sealed partial class ImportFolderChoice(ImportReviewViewModel owner, string path, ImportDirectory[] members,
    int depth, bool expands, string? label = null) : ViewModelBase
{
    public string Path { get; } = path;
    public string Label => Path.Length == 0 ? "Files at the top level" : label ?? Path;
    public Thickness Indent => new(Math.Min(depth, 6) * 16, 0, 0, 0);
    public bool CanExpand => expands;
    public bool Expanded => owner.Current.Expanded.Contains(Path);
    public string ToggleLabel => (Expanded ? "Collapse " : "Expand ") + Path;
    public string Total
    {
        get
        {
            int count = members.Sum(d => d.Count);
            return count == 1 ? "1 file" : $"{count:N0} files";
        }
    }

    public bool? Checked
    {
        get => members.All(d => d.Selected) ? true : members.Any(d => d.Selected) ? null : false;
        set
        {
            if (value is null || Checked == value)
            {
                return;
            }
            foreach (var member in members)
            {
                member.Selected = value.Value;
            }
            owner.SelectionChanged();
        }
    }

    [RelayCommand]
    private void Expand() => owner.Toggle(Path);

    internal void Refresh() => OnPropertyChanged(nameof(Checked));
}
