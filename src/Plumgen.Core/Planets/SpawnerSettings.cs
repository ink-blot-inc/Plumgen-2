namespace Plumgen.Core.Planets;

/// <summary>planet assignments and weights exported to the biome filename table and sub-biome tile lists.</summary>
/// <remarks>
/// every list keeps its order: the game reads these lists by position, and the export writes them in this order.
/// </remarks>
public sealed class SpawnerSettings
{
    /// <summary>a full copy: changing it doesn't change this one (for undo).</summary>
    public SpawnerSettings Copy()
    {
        var copy = new SpawnerSettings();
        foreach (PlanetType planetType in PlanetTypes)
        {
            var planetTypeCopy = new PlanetType(planetType.Name);
            planetTypeCopy.SubBiomeFiles.AddRange(planetType.SubBiomeFiles); // records: never change
            copy.PlanetTypes.Add(planetTypeCopy);
        }
        copy.ValidStartPlanets.AddRange(ValidStartPlanets);
        copy.ValidPurpleMoons.AddRange(ValidPurpleMoons);
        copy.ValidGiantPlanets.AddRange(ValidGiantPlanets);
        copy.UniversalTileTypes.AddRange(UniversalTileTypes.Select(row => row.Copy()));
        foreach (SubBiome subBiome in SubBiomes)
        {
            var subBiomeCopy = new SubBiome(subBiome.Filename) { ImportedXml = subBiome.ImportedXml, RequiresVanillaTemplate = subBiome.RequiresVanillaTemplate };
            subBiomeCopy.TileTypes.AddRange(subBiome.TileTypes.Select(row => row.Copy()));
            copy.SubBiomes.Add(subBiomeCopy);
        }
        return copy;
    }

    /// <summary>the planet types (lush, toxic, ..., 17 in the current game) and their sub-biome files.</summary>
    public List<PlanetType> PlanetTypes { get; } = [];

    /// <summary>planet types the player's first planet can be (e.g. "toxic").</summary>
    public List<string> ValidStartPlanets { get; } = [];

    /// <summary>planet types a purple-system moon can be.</summary>
    public List<string> ValidPurpleMoons { get; } = [];

    /// <summary>planet types a giant planet can be.</summary>
    public List<string> ValidGiantPlanets { get; } = [];

    /// <summary>
    /// tile types shared across sub-biomes, such as caves and underwater areas. stored in
    /// <c>CommonExternalObjectLists</c>.
    /// </summary>
    public List<TileTypeRow> UniversalTileTypes { get; } = [];

    /// <summary>each sub-biome file's own tile types: which biomes spawn on its ground.</summary>
    public List<SubBiome> SubBiomes { get; } = [];
}

/// <summary>a planet type (e.g. "lush") and the sub-biome files it picks from.</summary>
public sealed class PlanetType
{
    public PlanetType(string name)
    {
        Name = name;
    }

    /// <summary>planet type name used in the game files.</summary>
    public string Name { get; }

    public List<SubBiomeFileOption> SubBiomeFiles { get; } = [];
}

/// <summary>weighted sub-biome option for a planet type (<c>GcBiomeFileListOption</c>).</summary>
/// <param name="Filename">e.g. "<c>METADATA/SIMULATION/SOLARSYSTEM/BIOMES/LUSH/LUSHBIOME.MXML</c>".</param>
/// <param name="Weight">how often it's picked, compared with the others.</param>
/// <param name="SubType">subtype identifier used by the game.</param>
/// <param name="PurpleSystemWeight">the weight in purple systems.</param>
public sealed record SubBiomeFileOption(string Filename, double Weight, string SubType, double PurpleSystemWeight);

/// <summary>tile row with its weight and the biome object files eligible to spawn there.</summary>
public sealed class TileTypeRow
{
    public TileTypeRow(string name, double weight)
    {
        Name = name;
        Weight = weight;
    }

    /// <summary>
    /// tile identifier. a numbered variant such as <c>Base2</c> creates a separate row for the same tile type.
    /// </summary>
    public string Name { get; set; }

    public double Weight { get; set; }

    public List<string> ObjectFiles { get; } = [];

    /// <summary>a copy with its own list of object files.</summary>
    public TileTypeRow Copy()
    {
        var copy = new TileTypeRow(Name, Weight);
        copy.ObjectFiles.AddRange(ObjectFiles);
        return copy;
    }
}

/// <summary>tile rows belonging to one sub-biome file.</summary>
public sealed class SubBiome
{
    public SubBiome(string filename)
    {
        Filename = filename;
    }

    /// <summary>sub-biome path including the import folder prefix.</summary>
    public string Filename { get; }

    // the selected source may be inside a pak or a temporary conversion folder. keep it for this session only.
    [System.Text.Json.Serialization.JsonIgnore]
    public string? ImportedXml { get; init; }

    // early mbin imports contain the tile mappings but no usable modern terrain data.
    [System.Text.Json.Serialization.JsonIgnore]
    public bool RequiresVanillaTemplate { get; init; }

    public List<TileTypeRow> TileTypes { get; } = [];
}
