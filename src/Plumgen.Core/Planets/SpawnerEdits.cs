using System.Globalization;
using System.Text.RegularExpressions;
using Plumgen.Core.Biomes;

namespace Plumgen.Core.Planets;

/// <summary>placement counts for the auto-place summary.</summary>
/// <param name="Added">new places on planet types (a biome on several planet types counts for each).</param>
/// <param name="Placed">biomes that matched at least one planet type.</param>
/// <param name="Unplaced">the names (last part) of biomes that matched none.</param>
public sealed record AutoPlaceResult(int Added, int Placed, IReadOnlyList<string> Unplaced);

/// <summary>
/// edits tile assignments, weights and starting planets. missing settings can be populated from vanilla data.
/// </summary>
public static partial class SpawnerEdits
{
    // strip the import folder prefix to recover the path used by the game.
    private const string ImportFolderName = "_BIOMES Xmls Folder Goes Here";

    /// <summary>
    /// compares game paths ignoring case, slash direction and the difference between spaces and underscores.
    /// </summary>
    public static bool SamePath(string a, string b) => Normalized(a) == Normalized(b);

    private static string Normalized(string path) => path.Replace('\\', '/').Replace(' ', '_').ToUpperInvariant();

    /// <summary>adds one entry per biome, skipping existing paths unless repeated placements are requested. returns the count added.</summary>
    public static int AddBiomes(TileTypeRow row, IEnumerable<Biome> biomes, bool allowDuplicates = false) =>
        AddPaths([row], biomes.Select(biome => SpawnerReferences.PathOf(biome.Name)), allowDuplicates);

    /// <summary>adds every biome to the first tile row of each planet type.</summary>
    public static int AddAll(SpawnerSettings spawner, IReadOnlyList<Biome> biomes, bool allowDuplicates = false) =>
        AddPaths(spawner.SubBiomes.Where(sub => sub.TileTypes.Count > 0).Select(sub => sub.TileTypes[0]),
            biomes.Select(biome => SpawnerReferences.PathOf(biome.Name)), allowDuplicates);

    // resolve paths once per batch. rows share path strings but keep separate lists for editing and undo.
    private static int AddPaths(IEnumerable<TileTypeRow> rows, IEnumerable<string> paths, bool allowDuplicates)
    {
        int added = 0;
        if (allowDuplicates)
        {
            var entries = paths.ToArray();
            foreach (var row in rows)
            {
                row.ObjectFiles.AddRange(entries);
                added += entries.Length;
            }
            return added;
        }

        var unique = paths.Select(file => (File: file, Key: Normalized(file)))
            .DistinctBy(path => path.Key, StringComparer.Ordinal).ToArray();
        var existing = new HashSet<string>(StringComparer.Ordinal);
        foreach (var row in rows)
        {
            var files = row.ObjectFiles;
            files.EnsureCapacity(unique.Length);
            existing.Clear();
            foreach (string file in files)
            {
                existing.Add(Normalized(file));
            }
            foreach (var path in unique)
            {
                if (!existing.Contains(path.Key))
                {
                    files.Add(path.File);
                    added++;
                }
            }
        }
        return added;
    }

    /// <summary>
    /// assigns each biome to the first tile row on matching planet types. matches come from the biome name or prop
    /// tags calculated by <see cref="BiomeTags"/>.
    /// </summary>
    public static AutoPlaceResult AutoPlace(SpawnerSettings spawner, IReadOnlyList<Biome> biomes, bool allowDuplicates = false)
    {
        // batch matches by row so a large auto-place only checks each row's existing files once.
        var targets = spawner.SubBiomes.Where(sub => sub.TileTypes.Count > 0)
            .Select(sub => (File: GamePath(sub.Filename), Row: sub.TileTypes[0], Paths: new List<string>())).ToArray();
        int placed = 0;
        var unplaced = new List<string>();
        foreach (Biome biome in biomes)
        {
            IReadOnlySet<string> words = BiomeTags.PlacementWords(biome);
            string? path = null;
            foreach (var target in targets)
            {
                if (target.File is { } file && BiomeTags.Matches(words, file))
                {
                    path ??= SpawnerReferences.PathOf(biome.Name);
                    target.Paths.Add(path);
                }
            }
            if (path is not null)
            {
                placed++;
            }
            else
            {
                unplaced.Add(biome.Name[(biome.Name.LastIndexOf('/') + 1)..]);
            }
        }
        int added = 0;
        foreach (var target in targets)
        {
            if (target.Paths.Count > 0)
            {
                added += AddPaths([target.Row], target.Paths, allowDuplicates);
            }
        }
        return new AutoPlaceResult(added, placed, unplaced);
    }

    // returns the game-relative path after the import folder, or null when absent.
    private static string? GamePath(string filename)
    {
        int at = filename.IndexOf(ImportFolderName, StringComparison.Ordinal);
        return at < 0 ? null : filename[(at + ImportFolderName.Length)..];
    }

    /// <summary>
    /// formats a sub-biome filename as a short tab label, e.g. <c>barrencoralbiome.MXML</c> becomes barrencoral.
    /// </summary>
    public static string ShortName(string filename) =>
        DisplayPath(filename).Split(" / ")[^1].Replace("biome", "").Replace("Biome", "").Replace("BIOME", "");

    /// <summary>formats the sub-biome path for display without its extension.</summary>
    public static string DisplayPath(string filename)
    {
        string path = GamePath(filename) ?? filename;
        foreach (string extension in new[] { ".exml", ".EXML", ".mxml", ".MXML" })
        {
            path = path.Replace(extension, "");
        }
        return string.Join(" / ", path.Split('/', '\\').Where(part => part.Length > 0).Select(Common.PythonText.Title));
    }

    // typed by the user

    /// <summary>
    /// a new universal tile type typed as "&lt;tile type&gt;&lt;number&gt; &lt;weight&gt;", e.g. "cave3 0.5"; null if it isn't in that form.
    /// </summary>
    public static TileTypeRow? ParseTileType(string text)
    {
        Match match = NewTileType().Match(text);
        return match.Success ? new TileTypeRow(match.Groups[1].Value, double.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture)) : null;
    }

    [GeneratedRegex(@"^([a-zA-Z]+\d+) (\d+(?:\.\d+)?)$")]
    private static partial Regex NewTileType();

    /// <summary>parses a nonnegative weight and returns null for invalid input.</summary>
    public static double? ParseWeight(string text) =>
        Weight().IsMatch(text) ? double.Parse(text, CultureInfo.InvariantCulture) : null;

    [GeneratedRegex(@"^\d+(\.\d+)?$")]
    private static partial Regex Weight();

    /// <summary>planet type names contain only letters, e.g. "lush".</summary>
    public static bool IsPlanetTypeName(string text) => PlanetTypeName().IsMatch(text);

    [GeneratedRegex("^[a-zA-Z]+$")]
    private static partial Regex PlanetTypeName();

    // vanilla settings

    /// <summary>lists missing planet weights, universal tile types and sub-biome tile types.</summary>
    public static IReadOnlyList<string> Missing(SpawnerSettings spawner)
    {
        var missing = new List<string>();
        if (spawner.PlanetTypes.Count == 0)
        {
            missing.Add("biome weights per planet type");
        }
        if (spawner.UniversalTileTypes.Count == 0)
        {
            missing.Add("universal tile types");
        }
        if (spawner.SubBiomes.Count == 0)
        {
            missing.Add("sub-biome tile types");
        }
        return missing;
    }

    /// <summary>
    /// fills missing settings from <paramref name="vanilla"/>. always replace starting planets, purple moons and
    /// giant planets.
    /// </summary>
    public static void FillMissing(SpawnerSettings spawner, SpawnerSettings vanilla)
    {
        if (spawner.PlanetTypes.Count == 0)
        {
            spawner.PlanetTypes.AddRange(vanilla.PlanetTypes);
        }
        if (spawner.UniversalTileTypes.Count == 0)
        {
            spawner.UniversalTileTypes.AddRange(vanilla.UniversalTileTypes);
        }
        if (spawner.SubBiomes.Count == 0)
        {
            spawner.SubBiomes.AddRange(vanilla.SubBiomes);
        }
        Replace(spawner.ValidStartPlanets, vanilla.ValidStartPlanets);
        Replace(spawner.ValidPurpleMoons, vanilla.ValidPurpleMoons);
        Replace(spawner.ValidGiantPlanets, vanilla.ValidGiantPlanets);
    }

    /// <summary>'reset to vanilla' (step 2): everything from <paramref name="vanilla"/> (the biomes are kept).</summary>
    public static void ReplaceAll(SpawnerSettings spawner, SpawnerSettings vanilla)
    {
        Replace(spawner.PlanetTypes, vanilla.PlanetTypes);
        Replace(spawner.UniversalTileTypes, vanilla.UniversalTileTypes);
        Replace(spawner.SubBiomes, vanilla.SubBiomes);
        Replace(spawner.ValidStartPlanets, vanilla.ValidStartPlanets);
        Replace(spawner.ValidPurpleMoons, vanilla.ValidPurpleMoons);
        Replace(spawner.ValidGiantPlanets, vanilla.ValidGiantPlanets);
    }

    // in place: the lists are the project's own, other code may hold them
    private static void Replace<T>(List<T> list, IEnumerable<T> items)
    {
        var copy = items.ToList();
        list.Clear();
        list.AddRange(copy);
    }
}
