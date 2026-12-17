using Plumgen.App.BuildBiomes;
using Plumgen.App.Dialogs;
using Plumgen.App.Shell;
using Plumgen.Core;
using Plumgen.Core.Biomes;
using Plumgen.Core.Common;
using Plumgen.Core.GameData;
using Plumgen.Core.Planets;
using Plumgen.Core.Validation;
using Plumgen.GameFiles;
using Plumgen.GameFiles.Export;
using Plumgen.GameFiles.GameData;
using Plumgen.GameFiles.Import;

namespace Plumgen.App.Export;

/// <summary>
/// updates each imported mod independently without changing the open project. excludes special objects entries,
/// applies mandatory crash fixes and fills missing planet settings from vanilla data. reports any mods that still fail
/// export checks.
/// </summary>
public sealed class SeveralModsUpdate
{
    private readonly AppFolders _folders;
    private readonly StatusBarViewModel _status;
    private readonly IDialogService _dialogs;
    private readonly ExportViewModel _export;
    private readonly Func<ValidationSettings> _validationSettings;
    private readonly PythonRandom _random;
    private readonly Action _showExport;

    /// <param name="validationSettings">settings for mandatory crash fixes.</param>
    /// <param name="random">shared random source for validation.</param>
    /// <param name="showExport">opens the export view to display progress and results.</param>
    public SeveralModsUpdate(AppFolders folders, StatusBarViewModel status, IDialogService dialogs, ExportViewModel export,
        Func<ValidationSettings> validationSettings, PythonRandom random, Action showExport)
    {
        _folders = folders;
        _status = status;
        _dialogs = dialogs;
        _export = export;
        _validationSettings = validationSettings;
        _random = random;
        _showExport = showExport;
    }

    public async Task RunAsync()
    {
        string importFolder = _folders.BiomesToImport;
        if (_export.IsExporting || _export.CheckingCompiler || await ImportFolderChecks.ChooseAsync(importFolder, _dialogs, _status, "update") is not { } plan)
        {
            return;
        }
        List<string> mods = plan.Mods.Where(mod => mod.SelectedCount > 0).Select(mod => mod.Name)
            .OrderDescending(StringComparer.Ordinal).ToList();
        if (!await ConfirmAsync(mods))
        {
            _status.Show("No mods updated.");
            return;
        }

        if (await _dialogs.AskGameVersionAsync() is not { } version)
        {
            _status.Show("No mods updated.");
            return;
        }
        using var source = await ImportFolderChecks.PrepareAsync(plan, _export.SelectedCompiler, _dialogs, _status);
        if (source is null)
        {
            return;
        }
        _showExport();
        ValidationSettings settings = _validationSettings();
        Log.Info($"Updating {mods.Count} mods from '{importFolder}' ({version}).");
        await _export.UpdateSeveralModsAsync(mods, mod => Prepare(source.ImportMod(mod, version), settings, _random));
    }

    private async Task<bool> ConfirmAsync(List<string> mods)
    {
        string list = string.Join("\n", mods.Take(10).Select(mod => $"• {mod}")) + (mods.Count > 10 ? $"\n...and {mods.Count - 10} more" : "");
        string example = ExportChecks.WithAuthor(_export.BiomesName + ExportChecks.NamePart(mods[0]), _export.Author.Trim());
        return await _dialogs.ConfirmAsync("Bulk Import & Update?",
            $"Export each selected mod separately?\n\n{list}\n\nChoose the game version these files came from. " +
            "PLUMGEN excludes special objects, applies crash fixes and restores missing planet settings from the game defaults.\n\n" +
            $"Each export uses the names from step 3 plus the mod name, for example ‘{example}’. " +
            "The summary lists any mods skipped for safety. Your current project is unaffected.",
            $"Update {mods.Count} Mods", "Cancel");
    }

    /// <summary>imports and repairs one mod on a background thread.</summary>
    public static ModToUpdate Prepare(string importFolder, string modFolder, ImportGameVersion version, ValidationSettings settings, PythonRandom random)
    {
        return Prepare(BiomeFolderImport.Import(importFolder, version, modFolder: modFolder), settings, random);
    }

    private static ModToUpdate Prepare(ImportResult imported, ValidationSettings settings, PythonRandom random)
    {
        var notes = new List<string>();
        var project = new Project { Spawner = imported.Spawner };
        List<Biome> special = imported.SpecialObjectBiomes.ToList();
        project.Biomes.AddRange(imported.Biomes.Where(biome => !special.Contains(biome)));
        if (special.Count > 0)
        {
            notes.Add($"left out {special.Count} BIOMES/OBJECTS biomes (special props such as word stones)");
        }
        if (project.Biomes.Count == 0)
        {
            return new ModToUpdate(null, "no biomes found in it (are these files from the chosen game version?)", notes);
        }

        ValidationReport report = new BiomeValidator(random, settings)
            .Validate(project.Biomes, ValidationOptions.RequiredKeys, null, StandardLists.ModelsFor);
        if (report.ChangedAnything)
        {
            notes.Add($"crash fixes: {report.Summary()}");
        }
        if (SpawnerEdits.Missing(project.Spawner) is { Count: > 0 } missing)
        {
            SpawnerEdits.FillMissing(project.Spawner, VanillaSpawner.Load());
            notes.Add($"filled in from the vanilla game: {string.Join(", ", missing)}");
        }

        if (ExportChecks.Warnings(project).FirstOrDefault(warning => warning.Serious) is { } problem)
        {
            return new ModToUpdate(null, $"{problem.Summary} Import it on its own to fix it in step 2.", notes);
        }
        notes.AddRange(ExportChecks.Warnings(project).Select(warning => warning.Summary));
        return new ModToUpdate(project, null, notes);
    }
}
