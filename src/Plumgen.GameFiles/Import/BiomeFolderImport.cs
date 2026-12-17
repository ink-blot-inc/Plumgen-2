using System.Runtime.ExceptionServices;
using System.Xml.Linq;
using Plumgen.Core.Biomes;
using Plumgen.Core.Planets;

namespace Plumgen.GameFiles.Import;

/// <summary>
/// imports biome object files, then merges planet settings from the biome indexes and combines tile rows for matching
/// sub-biomes.
/// </summary>
public static class BiomeFolderImport
{
    /// <param name="importFolder">root containing the staged biome folders.</param>
    /// <param name="progress">reports the file count and current operation.</param>
    /// <param name="cancellation">checked between files.</param>
    /// <param name="modFolder">optional single mod to import.</param>
    /// <param name="modFolders">selected roots from one mod in a batch.</param>
    public static ImportResult Import(
        string importFolder,
        ImportGameVersion version,
        IProgress<ImportProgress>? progress = null,
        CancellationToken cancellation = default,
        string? modFolder = null, IReadOnlySet<string>? modFolders = null)
    {
        List<string> files = ListFiles(importFolder, modFolder, modFolders);
        List<string> biomeFiles = files.Where(IsBiomeFile).ToList();
        List<string> biomeFileNamesFiles = files.Where(BiomeFileNamesXml.IsBiomeFileNamesFile).ToList();
        var counter = new ProgressCounter(progress, biomeFiles.Count + biomeFileNamesFiles.Count);

        // bound the number of decoded xml documents being parsed at once, even on
        // high-core machines. merge results in file order after the parallel pass.
        FileContent[] contents = new FileContent[biomeFiles.Count];
        ExceptionDispatchInfo?[] errors = new ExceptionDispatchInfo?[biomeFiles.Count];
        Parallel.For(0, biomeFiles.Count, new ParallelOptions { CancellationToken = cancellation, MaxDegreeOfParallelism = Math.Min(8, Environment.ProcessorCount) }, i =>
        {
            try
            {
                contents[i] = ReadBiomeFile(biomeFiles[i], version);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                errors[i] = ExceptionDispatchInfo.Capture(e);
            }
            counter.Next($"Reading: {ImportPaths.PathFromImportFolder(importFolder, StagedObjects.DisplayPath(biomeFiles[i]))}");
        });
        // a broken file stops the import with the same error as when reading one by one: the first one's
        errors.FirstOrDefault(error => error is not null)?.Throw();

        var result = new ImportResult { HasPlanetList = biomeFileNamesFiles.Count > 0 };
        for (int i = 0; i < biomeFiles.Count; i++)
        {
            if (contents[i].Props is { } props)
            {
                AddBiome(result, importFolder, biomeFiles[i], props);
            }
        }

        foreach (string file in biomeFileNamesFiles)
        {
            cancellation.ThrowIfCancellationRequested();
            counter.Next($"Reading biome file list: {ImportPaths.PathFromImportFolder(importFolder, file)}");
            MergeBiomeFileNames(result.Spawner, BiomeFileNamesXml.Read(Load(file)));
        }

        for (int i = 0; i < biomeFiles.Count; i++)
        {
            if (contents[i].TileTypes is { } rows)
            {
                AddSubBiome(result.Spawner, ImportPaths.PathFromImportFolder(importFolder, biomeFiles[i]), rows, contents[i].TileSource);
            }
        }
        return result;
    }

    // what a biome file holds: props (a biome objects file), tile types (a sub-biome file), both, or neither
    private readonly record struct FileContent(Dictionary<PropCategory, List<Prop>>? Props, List<TileTypeRow>? TileTypes, string? TileSource);

    // most biome files are colour palettes etc.: a quick text search first saves parsing them
    private static FileContent ReadBiomeFile(string file, ImportGameVersion version)
    {
        if (StagedObjects.IsPacked(file))
        {
            return new FileContent(BiomeObjectsXml.ReadProps(StagedObjects.Read(file), version), null, null);
        }
        string text = File.ReadAllText(file);
        bool hasProps = text.Contains(BiomeObjectsXml.Marker, StringComparison.Ordinal);
        bool hasTileTypes = text.Contains(TileTypesListName, StringComparison.Ordinal);
        if (!hasProps && !hasTileTypes)
        {
            return default;
        }
        XDocument document = Parse(text, file);
        return new FileContent(
            hasProps ? BiomeObjectsXml.ReadProps(document, version) : null,
            hasTileTypes ? TileTypesXml.ReadRows(document, TileTypesListName) : null, hasTileTypes && (string?)document.Root?.Attribute("requiresVanillaTemplate") != "true" ? text : null);
    }

    private const string TileTypesListName = "ExternalObjectLists";

    private static bool IsRegularEntry(string path) => (File.GetAttributes(path) & FileAttributes.ReparsePoint) == 0;

    /// <summary>
    /// enumerates staged mod folders in <see cref="ModFolders"/> order. read files in each folder before descending
    /// into alphabetically sorted subfolders. skip loose files at the staging root.
    /// </summary>
    /// <param name="modFolder">only this mod folder's files; null: every mod's.</param>
    /// <param name="modFolders">limit a bulk import to this set of staged roots.</param>
    public static List<string> ListFiles(string importFolder, string? modFolder = null, IReadOnlySet<string>? modFolders = null)
    {
        var files = new List<string>();
        foreach (string name in ModFolders(importFolder).Where(name => (modFolder is null || name == modFolder) && (modFolders is null || modFolders.Contains(name))))
        {
            AddFilesOf(Path.Combine(importFolder, name), files);
        }
        return files;

        static void AddFilesOf(string folder, List<string> files)
        {
            files.AddRange(Directory.GetFiles(folder).Where(IsRegularEntry).Order(StringComparer.OrdinalIgnoreCase));
            foreach (string subfolder in Directory.GetDirectories(folder).Where(IsRegularEntry).Order(StringComparer.OrdinalIgnoreCase))
            {
                AddFilesOf(subfolder, files);
            }
        }
    }

    /// <summary>processes mod folders in reverse alphabetical order to preserve merge precedence.</summary>
    public static List<string> ModFolders(string importFolder) =>
        Directory.GetDirectories(importFolder).Where(IsRegularEntry).Select(Path.GetFileName).OfType<string>()
            .OrderByDescending(name => name, StringComparer.Ordinal).ToList();

    /// <summary>a file that may hold props or tile types: .mxml/.exml, but not a biomefilenames / biomelistperstartype file.</summary>
    private static bool IsBiomeFile(string file)
    {
        string name = Path.GetFileName(file).ToLowerInvariant();
        return (StagedObjects.IsPacked(file) || name.EndsWith(".exml", StringComparison.Ordinal) || name.EndsWith(".mxml", StringComparison.Ordinal))
            && !name.Contains("biomefilename", StringComparison.Ordinal)
            && !name.Contains("biomelistperstartype", StringComparison.Ordinal);
    }


    private static XDocument Load(string file) => Parse(File.ReadAllText(file), file);

    private static XDocument Parse(string text, string file)
    {
        try
        {
            return GameXml.Parse(text);
        }
        catch (System.Xml.XmlException e)
        {
            throw new FormatException($"{Path.GetFileName(file)} isn't valid XML: {e.Message}", e);
        }
    }

    private static void AddBiome(ImportResult result, string importFolder, string file, Dictionary<PropCategory, List<Prop>> props)
    {
        if (props.Values.All(list => list.Count == 0))
        {
            return;
        }
        var biome = new Biome(ImportPaths.BiomeName(importFolder, file));
        foreach ((PropCategory category, List<Prop> list) in props)
        {
            biome.PropsIn(category).AddRange(list);
        }
        result.Biomes.Add(biome);
    }

    // merge tile rows with matching names and weights across copies of the same sub-biome.
    private static void AddSubBiome(SpawnerSettings spawner, string path, List<TileTypeRow> rows, string? source)
    {
        if (rows.Count == 0)
        {
            return;
        }
        string fileName = Path.GetFileNameWithoutExtension(path);
        SubBiome? existing = spawner.SubBiomes.FirstOrDefault(s => Path.GetFileNameWithoutExtension(s.Filename) == fileName);
        if (existing is null)
        {
            var subBiome = new SubBiome(path) { ImportedXml = source, RequiresVanillaTemplate = source is null };
            subBiome.TileTypes.AddRange(rows);
            spawner.SubBiomes.Add(subBiome);
            return;
        }
        MergeRows(existing.TileTypes, rows);
    }

    private static void MergeRows(List<TileTypeRow> existingRows, IEnumerable<TileTypeRow> newRows)
    {
        foreach (TileTypeRow row in newRows)
        {
            TileTypeRow? sameRow = existingRows.FirstOrDefault(r => r.Name == row.Name && r.Weight.Equals(row.Weight));
            if (sameRow is null)
            {
                existingRows.Add(row);
            }
            else
            {
                sameRow.ObjectFiles.AddRange(row.ObjectFiles);
            }
        }
    }

    // merge new planet types and files into the existing index. later entries override the weight of a repeated file.
    private static void MergeBiomeFileNames(SpawnerSettings into, SpawnerSettings from)
    {
        foreach (PlanetType planetType in from.PlanetTypes)
        {
            PlanetType? existing = into.PlanetTypes.FirstOrDefault(p => p.Name == planetType.Name);
            if (existing is null)
            {
                into.PlanetTypes.Add(planetType);
                continue;
            }
            foreach (SubBiomeFileOption option in planetType.SubBiomeFiles)
            {
                int index = existing.SubBiomeFiles.FindIndex(o => o.Filename == option.Filename);
                if (index < 0)
                {
                    existing.SubBiomeFiles.Add(option);
                }
                else
                {
                    // update only the weight so the subtype and purple-system weight survive the merge.
                    existing.SubBiomeFiles[index] = existing.SubBiomeFiles[index] with { Weight = option.Weight };
                }
            }
        }

        MergeRows(into.UniversalTileTypes, from.UniversalTileTypes);
        AddMissing(into.ValidStartPlanets, from.ValidStartPlanets);
        AddMissing(into.ValidPurpleMoons, from.ValidPurpleMoons);
        AddMissing(into.ValidGiantPlanets, from.ValidGiantPlanets);

        static void AddMissing(List<string> into, IEnumerable<string> from) =>
            into.AddRange(from.Where(item => !into.Contains(item)).Distinct());
    }

    private sealed class ProgressCounter(IProgress<ImportProgress>? progress, int total)
    {
        private int _done;

        // called from several threads at once while files are read in parallel
        public void Next(string description)
        {
            int done = Interlocked.Increment(ref _done);
            progress?.Report(new ImportProgress(done, total, description));
        }
    }
}

/// <summary>what an import found: the biomes, and the planet settings.</summary>
public sealed class ImportResult
{
    /// <summary>the number of planet types the current game has: fewer means the mod was made for an old version.</summary>
    public const int CurrentPlanetTypeCount = 17;

    public List<Biome> Biomes { get; } = [];

    public SpawnerSettings Spawner { get; } = new();

    /// <summary>
    /// identifies objects and vfx entries that may contain interactive props such as knowledge stones. re-exporting
    /// them can disable interaction.
    /// </summary>
    public IEnumerable<Biome> SpecialObjectBiomes =>
        Biomes.Where(b => b.Name.Contains("/Objects/", StringComparison.Ordinal) || b.Name.Contains("vfx", StringComparison.Ordinal));

    // spawner supplies vanilla defaults for biome-only imports. check the count only for an actual list.
    internal bool HasPlanetList { get; init; }
    public bool HasOutdatedPlanetTypes => HasPlanetList && Spawner.PlanetTypes.Count < CurrentPlanetTypeCount;
}

/// <summary>how far an import is: <paramref name="Done"/> of <paramref name="Total"/> steps.</summary>
public sealed record ImportProgress(int Done, int Total, string Description);
