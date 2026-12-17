using System.Text.Json;
using CommunityToolkit.Mvvm.Input;
using Plumgen.App.Dialogs;
using Plumgen.App.Shell;
using Plumgen.Core;
using Plumgen.Core.Biomes;
using Plumgen.Core.Editing;
using Plumgen.GameFiles;
using Plumgen.GameFiles.Presets;

namespace Plumgen.App.BuildBiomes;

/// <summary>saves and loads individual biomes as json presets compatible with plumgen 1.</summary>
/// <param name="selectedBiome">the selected biome (null if none).</param>
/// <param name="show">shows the biome list again and selects this biome.</param>
public sealed partial class PresetsViewModel(Project project, AppFolders folders, StatusBarViewModel status,
    IDialogService dialogs, EditHistory history, Func<Biome?> selectedBiome, Action<Biome> show) : ViewModelBase
{
    private string FolderName => Path.GetFileName(folders.Presets);

    /// <summary>saves a json preset using the final segment of the biome path as the filename.</summary>
    [RelayCommand]
    private async Task SaveAsync()
    {
        if (selectedBiome() is not { } biome)
        {
            status.ShowError("Select the biome you want to save as a preset first.");
            return;
        }
        string fileName = $"{biome.Name.Replace('\\', '/').Split('/')[^1]}.json";
        string path = Path.Combine(folders.Presets, fileName);
        string replaces = File.Exists(path) ? "\n\nA preset with this name already exists: it will be replaced." : "";
        if (!await dialogs.ConfirmAsync("Save Biome as Preset?",
                $"Save '{biome.Name}' to the '{FolderName}' folder as '{fileName}'?{replaces}\n\n" +
                "Use Load Preset to reuse this biome in other projects."))
        {
            return;
        }
        try
        {
            Directory.CreateDirectory(folders.Presets);
            BiomePresetFile.Save(biome, path);
            status.Show($"Saved preset '{FolderName}/{fileName}'.");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Log.Error($"Saving the preset '{path}' failed.", e);
            status.ShowError($"Couldn't save the preset: {e.Message}");
        }
    }

    /// <summary>appends the selected presets to the biome list.</summary>
    [RelayCommand]
    private async Task LoadAsync()
    {
        List<string> files = Directory.Exists(folders.Presets)
            ? Directory.GetFiles(folders.Presets, "*.json").Select(Path.GetFileName).OfType<string>().Order(StringComparer.OrdinalIgnoreCase).ToList()
            : [];
        if (files.Count == 0)
        {
            status.ShowError($"There are no presets in '{FolderName}' yet. Select a biome and choose Save Preset to create one.");
            return;
        }
        IReadOnlyList<string> picked = await dialogs.PickAsync(new PickQuestion("Load Biome Preset",
            "Double-click a preset to load it. Hold Ctrl while clicking to select several.", files, "Add to Biome List"));
        if (picked.Count == 0)
        {
            return;
        }

        UndoPoint before = history.Before([]);
        var loaded = new List<Biome>();
        var renamed = new List<string>();
        foreach (string file in picked)
        {
            Biome? biome = Read(Path.Combine(folders.Presets, file));
            if (biome is null)
            {
                continue;
            }
            // assign a unique name to prevent an export from overwriting an existing biome.
            if (project.Biomes.Any(other => other.Name == biome.Name))
            {
                string oldName = biome.Name;
                biome.Name = BiomeNames.CopyName(oldName, project.Biomes.Select(other => other.Name));
                renamed.Add($"'{oldName}' as '{biome.Name}'");
            }
            project.Biomes.Add(biome);
            loaded.Add(biome);
        }
        if (loaded.Count == 0)
        {
            return; // read already reported the error.
        }
        history.Done(loaded.Count == 1 ? "Load preset" : $"Load {loaded.Count} presets", before);
        show(loaded[^1]);

        string message = loaded.Count == 1 ? $"Loaded preset '{loaded[0].Name}'." : $"Loaded {loaded.Count} presets.";
        if (renamed.Count > 0)
        {
            message += $" To avoid duplicate names, PLUMGEN loaded {string.Join(", ", renamed)}.";
        }
        if (loaded.Count < picked.Count)
        {
            status.ShowError($"{message} PLUMGEN couldn't read {picked.Count - loaded.Count} more. See plumgen.log for details.");
        }
        else
        {
            status.Show(message);
        }
    }

    // return null on failure and report the read error in the log and status bar.
    private Biome? Read(string path)
    {
        try
        {
            return BiomePresetFile.Load(path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or FormatException
                                      or KeyNotFoundException or InvalidOperationException)
        {
            Log.Error($"Reading the preset '{path}' failed.", e);
            status.ShowError($"Couldn't read the preset '{Path.GetFileName(path)}': {e.Message}");
            return null;
        }
    }
}
