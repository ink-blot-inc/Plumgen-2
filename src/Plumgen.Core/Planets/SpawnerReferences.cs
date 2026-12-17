using Plumgen.Core.Biomes;

namespace Plumgen.Core.Planets;

/// <summary>converts biome names to game-relative mbin paths for use in the spawner.</summary>
public static class SpawnerReferences
{
    /// <summary>how the spawner lists the biome called <paramref name="biomeName"/>.</summary>
    public static string PathOf(string biomeName) =>
        $"METADATA/SIMULATION/SOLARSYSTEM/{biomeName.ToUpperInvariant().Replace(' ', '_')}.MBIN";

    /// <summary>how often the spawner lists <paramref name="path"/>: in sub-biome tile types, and in universal ones.</summary>
    public static (int SubBiomes, int Universal) Count(SpawnerSettings spawner, string path) =>
        (spawner.SubBiomes.SelectMany(subBiome => subBiome.TileTypes).Sum(row => row.ObjectFiles.Count(file => SamePath(file, path))),
         spawner.UniversalTileTypes.Sum(row => row.ObjectFiles.Count(file => SamePath(file, path))));

    /// <summary>shared by the spawner list and export. scan all tile types once, even for large projects.</summary>
    public static IEnumerable<Biome> Unplaced(Project project)
    {
        // add all can place the entire project on the first row. stop as soon as every
        // project path is accounted for, even when the remaining rows have millions of entries.
        var missing = project.Biomes.Select(biome => Normal(PathOf(biome.Name))).ToHashSet(StringComparer.Ordinal);
        var rows = project.Spawner.SubBiomes.SelectMany(subBiome => subBiome.TileTypes)
            .Concat(project.Spawner.UniversalTileTypes);
        foreach (TileTypeRow row in rows)
        {
            if (missing.Count == 0)
            {
                return [];
            }
            foreach (string file in row.ObjectFiles)
            {
                missing.Remove(Normal(file));
            }
        }
        return project.Biomes.Where(biome => missing.Contains(Normal(PathOf(biome.Name))));
    }

    /// <summary>replaces <paramref name="oldPath"/> with <paramref name="newPath"/> everywhere in the spawner.</summary>
    public static void Rename(SpawnerSettings spawner, string oldPath, string newPath)
    {
        foreach (TileTypeRow row in spawner.SubBiomes.SelectMany(subBiome => subBiome.TileTypes).Concat(spawner.UniversalTileTypes))
        {
            for (int i = 0; i < row.ObjectFiles.Count; i++)
            {
                if (SamePath(row.ObjectFiles[i], oldPath))
                {
                    row.ObjectFiles[i] = newPath;
                }
            }
        }
    }

    /// <summary>replaces paths in a single pass so swapping two biome names preserves both placements.</summary>
    public static int RenameMany(SpawnerSettings spawner, IReadOnlyDictionary<string, string> oldToNew)
    {
        var byNormal = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach ((string oldPath, string newPath) in oldToNew)
        {
            byNormal[Normal(oldPath)] = newPath;
        }
        int changed = 0;
        foreach (TileTypeRow row in spawner.SubBiomes.SelectMany(subBiome => subBiome.TileTypes).Concat(spawner.UniversalTileTypes))
        {
            for (int i = 0; i < row.ObjectFiles.Count; i++)
            {
                if (byNormal.TryGetValue(Normal(row.ObjectFiles[i]), out string? newPath))
                {
                    row.ObjectFiles[i] = newPath;
                    changed++;
                }
            }
        }
        return changed;
    }

    // older exports used spaces in filenames. treat them as underscores and ignore case and slash direction.
    private static bool SamePath(string a, string b) => Normal(a) == Normal(b);

    private static string Normal(string path) => path.Replace('\\', '/').Replace(' ', '_').ToUpperInvariant();
}
