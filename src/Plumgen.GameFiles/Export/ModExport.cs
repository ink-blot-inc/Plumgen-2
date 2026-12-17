using System.Xml.Linq;
using Plumgen.Core;
using Plumgen.Core.Biomes;
using Plumgen.Core.Common;
using Plumgen.Core.Planets;
using Plumgen.GameFiles.Export.HqTrees;
using Plumgen.GameFiles.MbinCompiler;
using Plumgen.GameFiles.Paks;

namespace Plumgen.GameFiles.Export;

/// <summary>folder names and optional model sets for an export.</summary>
/// <param name="BiomesName">the biomes mod's folder name (with " by &lt;author&gt;" already added).</param>
/// <param name="SpawnerName">the spawner mod's folder name.</param>
/// <param name="UpdatedModels">'export updated models': the 'models' folder.</param>
/// <param name="CustomHqTrees">'export custom hq trees': the 'custommodels' folder (needs the game's pcbanks folder).</param>
public sealed record ModExportOptions(string BiomesName, string SpawnerName, bool UpdatedModels, bool CustomHqTrees);

/// <summary>an exported mod's folders: "exports/new mod &lt;date time&gt;/...".</summary>
public sealed class ExportedModFolders
{
    /// <summary>the folder the mod goes in, under "ready to install" (copied into the game's mods folder).</summary>
    public const string ModsFolderName = "Ready to Install";

    /// <param name="label">added to the folder's name, e.g. the mod folder's name when several mods are updated at once
    /// ("new mod 2026-10-27 231500 biomes2"); null: none.</param>
    public ExportedModFolders(string exportedMods, DateTime time, ModExportOptions options, string? label = null)
    {
        string requested = SafePaths.Inside(exportedMods, $"New Mod {time:yyyy-MM-dd HHmmss}" + (label is null ? "" : $" {label}"));
        Root = requested;
        for (int number = 2; Path.Exists(Root); number++)
        {
            Root = $"{requested} ({number})";
        }
        Mxmls = Path.Combine(Root, "Source Files");
        MxmlBiomes = SafePaths.Inside(Mxmls, options.BiomesName);
        MxmlSpawner = SafePaths.Inside(Mxmls, options.SpawnerName);
        Mods = Path.Combine(Root, ModsFolderName);
        ModBiomes = SafePaths.Inside(Mods, options.BiomesName);
        ModSpawner = SafePaths.Inside(Mods, options.SpawnerName);
    }

    /// <summary>"new mod 2026-10-27 231500".</summary>
    public string Root { get; }

    /// <summary>the files as text, as written (the biomes mod's are compiled here).</summary>
    public string Mxmls { get; }

    public string MxmlBiomes { get; }

    public string MxmlSpawner { get; }

    /// <summary>the finished mods: the folders to copy into the game.</summary>
    public string Mods { get; }

    public string ModBiomes { get; }

    public string ModSpawner { get; }
}

/// <summary>how far the export has got: which step (e.g. "step 2/6: writing sub-biome tile types"), and in it.</summary>
public readonly record struct ExportProgress(string Step, WorkProgress Work);

/// <summary>compilation status and problems encountered during export.</summary>
/// <param name="Compiled">whether mbincompiler compiled the biomes mod (no: the mod isn't finished, see the problems).</param>
/// <param name="Problems">what needs checking; the mod was still exported.</param>
public sealed record ModExportResult(ExportedModFolders Folders, bool Compiled, IReadOnlyList<string> Problems);

/// <summary>
/// writes models, sub-biome tiles, biome objects and the planet index before compilation. optional model failures
/// produce warnings. a failed required step stops the export.
/// </summary>
public sealed class ModExport
{
    private readonly AppFolders _folders;
    private readonly IMbinCompiler? _mbinCompiler;
    private readonly PythonRandom _random;

    /// <param name="mbinCompiler">compiler to use, or null to write source files only.</param>
    /// <param name="random">random source for tree and grass colours.</param>
    public ModExport(AppFolders folders, IMbinCompiler? mbinCompiler, PythonRandom random)
    {
        _folders = folders;
        _mbinCompiler = mbinCompiler;
        _random = random;
    }

    /// <summary>the vanilla files the export can't do without (the rest are checked as they're used).</summary>
    public static readonly IReadOnlyList<string> RequiredVanillaFiles = [SpawnerExport.BiomeFileNamesFile, BiomeObjectsExport.EmptyFileSource];

    /// <summary>the <see cref="RequiredVanillaFiles"/> missing from the vanilla game files folder.</summary>
    public IReadOnlyList<string> MissingVanillaFiles() =>
        RequiredVanillaFiles.Where(file => !File.Exists(Path.Combine(_folders.VanillaMxmls, file))).ToList();

    /// <param name="subBiomeSources">source paths for custom sub-biomes. missing files are reported and skipped.</param>
    /// <param name="pcbanksFolder">game archives used to build custom trees.</param>
    public async Task<ModExportResult> RunAsync(Project project, ModExportOptions options, ExportedModFolders folders,
        IReadOnlyDictionary<SubBiome, string> subBiomeSources, string? pcbanksFolder,
        IProgress<ExportProgress>? progress = null, CancellationToken cancellation = default)
    {
        var problems = new List<string>();
        var steps = new List<(string Name, Func<IProgress<WorkProgress>, Task> Run)>();
        if (options.UpdatedModels)
        {
            steps.Add(("Copying & updating model scenes", _ =>
            {
                problems.AddRange(Optional("Updated models", () => new ModelsExport(_folders.VanillaMxmls).WriteUpdatedScenes(folders.MxmlBiomes)));
                return Task.CompletedTask;
            }
            ));
            steps.Add(("Making space station parts solid", _ =>
            {
                problems.AddRange(Optional("Station parts", () => new ModelsExport(_folders.VanillaMxmls).WriteStationParts(folders.MxmlBiomes).Problems));
                return Task.CompletedTask;
            }
            ));
        }
        if (options.CustomHqTrees)
        {
            steps.Add(("Making custom HQ trees from the game's files", async work =>
                problems.AddRange(await MakeHqTreesAsync(folders, pcbanksFolder, work, cancellation).ConfigureAwait(false))));
        }
        steps.Add(("Writing sub-biome tile types", work =>
        {
            WriteSubBiomes(project.Spawner, folders, subBiomeSources, problems, work);
            return Task.CompletedTask;
        }
        ));
        steps.Add(("Writing biome object files", work =>
            WriteBiomeObjectFilesAsync(project.Biomes, folders, work, cancellation)));
        steps.Add(("Writing biomefilenames", _ =>
        {
            new SpawnerExport(_folders.VanillaMxmls).WriteBiomeFileNames(project.Spawner, folders.MxmlSpawner);
            return Task.CompletedTask;
        }
        ));
        bool compiled = false;
        steps.Add(("Compiling & organizing exported mod files", async work =>
            compiled = await CompileAndOrganizeAsync(folders, problems, work, cancellation).ConfigureAwait(false)));

        for (int i = 0; i < steps.Count; i++)
        {
            cancellation.ThrowIfCancellationRequested();
            string step = $"Step {i + 1}/{steps.Count}: {steps[i].Name}";
            progress?.Report(new ExportProgress(step, new WorkProgress(0, 0, "")));
            await steps[i].Run(new ForwardingProgress(step, progress)).ConfigureAwait(false);
        }
        Log.Info($"Exported '{options.BiomesName}' and '{options.SpawnerName}' to {folders.Root} ({problems.Count} problems)");
        return new ModExportResult(folders, compiled, problems);
    }

    // build in order to preserve seeded output. queue completed files for concurrent writes and bound the queue to
    // limit memory use.
    private async Task WriteBiomeObjectFilesAsync(List<Biome> biomes, ExportedModFolders folders, IProgress<WorkProgress> work,
        CancellationToken cancellation)
    {
        var export = new BiomeObjectsExport(_folders.VanillaMxmls, _random);
        // only write the last biome for each output path. this preserves sequential overwrite order and avoids
        // concurrent writes to the same file.
        var lastWithFile = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < biomes.Count; i++)
        {
            lastWithFile[BiomeObjectsExport.FileOf(biomes[i].Name)] = i;
        }
        using var savingSlots = new SemaphoreSlim(Math.Max(1, Environment.ProcessorCount - 1));
        var saving = new List<Task>(biomes.Count);
        try
        {
            for (int i = 0; i < biomes.Count; i++)
            {
                work.Report(new WorkProgress(i + 1, biomes.Count, $"Writing {biomes[i].Name}"));
                Biome biome = biomes[i];
                XDocument document = export.Build(biome); // also for a biome replaced later: it takes random numbers
                if (lastWithFile[BiomeObjectsExport.FileOf(biome.Name)] != i)
                {
                    continue;
                }
                await savingSlots.WaitAsync(cancellation).ConfigureAwait(false);
                saving.Add(Task.Run(() =>
                {
                    try
                    {
                        BiomeObjectsExport.Save(document, biome, folders.MxmlBiomes);
                    }
                    finally
                    {
                        savingSlots.Release();
                    }
                }, CancellationToken.None));
            }
        }
        finally
        {
            // every started save finishes before the export goes on, or stops: also when one failed
            await Task.WhenAll(saving).ConfigureAwait(false);
        }
    }

    // an optional step: its problems, or why it failed (the export goes on without it)
    private static IEnumerable<string> Optional(string what, Func<IEnumerable<string>> run)
    {
        try
        {
            return run().ToList();
        }
        catch (Exception e) when (e is IOException or InvalidDataException or System.Xml.XmlException or UnauthorizedAccessException)
        {
            Log.Error($"{what} not exported", e);
            return [$"{what} not exported: {e.Message}"];
        }
    }

    private void WriteSubBiomes(SpawnerSettings spawner, ExportedModFolders folders, IReadOnlyDictionary<SubBiome, string> sources,
        List<string> problems, IProgress<WorkProgress> work)
    {
        var export = new SpawnerExport(_folders.VanillaMxmls);
        for (int i = 0; i < spawner.SubBiomes.Count; i++)
        {
            SubBiome subBiome = spawner.SubBiomes[i];
            work.Report(new WorkProgress(i + 1, spawner.SubBiomes.Count, $"Writing sub-biome tile types: {Path.GetFileName(subBiome.Filename.Replace('\\', '/'))}"));
            if (SpawnerExport.IsVanilla(subBiome))
            {
                export.WriteSubBiome(subBiome, folders.MxmlSpawner);
            }
            else if (sources.TryGetValue(subBiome, out string? source))
            {
                export.WriteSubBiome(subBiome, folders.MxmlSpawner, source);
            }
            else
            {
                problems.Add($"Custom sub-biome file not exported (no file to start from): {SpawnerEdits.DisplayPath(subBiome.Filename)}");
            }
        }
    }

    private async Task<IReadOnlyList<string>> MakeHqTreesAsync(ExportedModFolders folders, string? pcbanksFolder, IProgress<WorkProgress> work,
        CancellationToken cancellation)
    {
        if (_mbinCompiler is null || pcbanksFolder is null || !Directory.Exists(pcbanksFolder))
        {
            return ["Custom HQ trees not made: they're made from the game's files, so PLUMGEN needs MBINCompiler and your PCBANKS folder. The rest of the mod is exported as usual."];
        }
        string customModels = Path.Combine(folders.MxmlBiomes, "CUSTOMMODELS");
        string workFolder = Path.Combine(folders.Root, "_HQ trees temp"); // the game's files, deleted when done
        try
        {
            GamePaks paks = GamePaks.Read(pcbanksFolder, work);
            var game = new DecompiledGameFiles(Path.Combine(workFolder, "_vanilla"), paks, _mbinCompiler, work);
            HqTreesResult result = await HqTreeModels.MakeAsync(game, folders.MxmlBiomes, work, cancellation).ConfigureAwait(false);
            await File.WriteAllTextAsync(Path.Combine(folders.Root, "HQ trees report.txt"), string.Join("\n", result.Report) + "\n", cancellation).ConfigureAwait(false);
            return result.Problems.Select(problem => $"Custom HQ trees: {problem} (details: 'HQ trees report.txt')").ToList();
        }
        catch (Exception e) when (e is GameFilesException or IOException or InvalidDataException or System.Xml.XmlException or UnauthorizedAccessException)
        {
            // don't export half-made trees
            if (Directory.Exists(customModels))
            {
                Directory.Delete(customModels, recursive: true);
            }
            Log.Error("Custom HQ trees not made", e);
            return [$"Custom HQ trees not made: {e.Message} The rest of the mod is exported as usual."];
        }
        finally
        {
            if (Directory.Exists(workFolder))
            {
                Directory.Delete(workFolder, recursive: true);
            }
        }
    }

    /// <summary>
    /// compile the biome files before preparing the installation folders. keep source files available if compilation
    /// fails.
    /// </summary>
    private async Task<bool> CompileAndOrganizeAsync(ExportedModFolders folders, List<string> problems, IProgress<WorkProgress> work,
        CancellationToken cancellation)
    {
        if (_mbinCompiler is null)
        {
            problems.Add($"MBINCompiler wasn't found, so the mod wasn't compiled. Its files are in: {folders.Mxmls}");
            return false;
        }
        // 'models' and 'custommodels' are only there if ticked
        string[] toCompile = new[] { "metadata", "models", "CUSTOMMODELS" }.Select(folder => Path.Combine(folders.MxmlBiomes, folder)).Where(Directory.Exists).ToArray();
        work.Report(new WorkProgress(0, 0, "Compiling MXML files to MBIN with MBINCompiler... (can take a while with many files)"));
        int exitCode = await _mbinCompiler.ConvertAsync(toCompile, work, cancellation).ConfigureAwait(false);
        if (exitCode != 0)
        {
            problems.Add(DotNetCheck.MeansRuntimeMissing(exitCode)
                ? $"MBINCompiler couldn't start: it needs Microsoft's .NET Runtime, which isn't installed. Get it at {DotNetCheck.AllVersionsPage}, then export again (no need to restart PLUMGEN)."
                : $"MBINCompiler reported a problem (exit code {exitCode}). Details: {_mbinCompiler.LogFile}");
            // a failed run can leave only some of the compiled files. keep them with the
            // source for diagnosis, without presenting a partial mod as ready to install.
            return false;
        }

        string[] biomeFiles = Files(folders.MxmlBiomes);
        string[] spawnerFiles = Files(folders.MxmlSpawner);
        int total = biomeFiles.Length + spawnerFiles.Length, done = 0;
        void Report(string file)
        {
            if (++done % 25 == 0 || done == total)
            {
                work.Report(new WorkProgress(done, total, $"Organizing mod files: {Path.GetFileName(file)}"));
            }
        }
        foreach (string file in biomeFiles)
        {
            Report(file);
            string target = Path.Combine(folders.ModBiomes, Path.GetRelativePath(folders.MxmlBiomes, file));
            if (file.EndsWith(".mbin", StringComparison.OrdinalIgnoreCase))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.Move(file, target, overwrite: true);
            }
            else if (file.EndsWith(".mxml", StringComparison.OrdinalIgnoreCase))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.Copy(file, target, overwrite: true);
            }
        }
        foreach (string file in spawnerFiles.Where(file => file.EndsWith(".mxml", StringComparison.OrdinalIgnoreCase)))
        {
            Report(file);
            string target = Path.ChangeExtension(Path.Combine(folders.ModSpawner, Path.GetRelativePath(folders.MxmlSpawner, file)), ".EXML");
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target, overwrite: true);
        }
        return true;
    }

    private static string[] Files(string folder) =>
        Directory.Exists(folder) ? Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories).ToArray() : [];

    // passes a step's progress on, with the step's name
    private sealed class ForwardingProgress(string step, IProgress<ExportProgress>? progress) : IProgress<WorkProgress>
    {
        public void Report(WorkProgress value) => progress?.Report(new ExportProgress(step, value));
    }
}
