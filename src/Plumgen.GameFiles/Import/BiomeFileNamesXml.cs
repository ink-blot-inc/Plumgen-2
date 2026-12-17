using System.Xml.Linq;
using Plumgen.Core.Planets;

namespace Plumgen.GameFiles.Import;

/// <summary>
/// reads planet assignments, universal tiles and eligible planet lists from <c>biomefilenames.MXML</c>.
/// </summary>
internal static class BiomeFileNamesXml
{
    /// <summary>fallback for files that predate the purple moon and giant planet lists.</summary>
    private static readonly string[] DefaultMoonAndGiantPlanetTypes =
        ["Lush", "Toxic", "Scorched", "Radioactive", "Frozen", "Barren", "Dead", "Weird", "Red", "Green", "Blue", "Swamp", "Lava"];

    // used when a file option doesn't say
    private const string DefaultWeight = "1";
    private const string DefaultSubType = "Standard";
    private const string DefaultPurpleSystemWeight = "0.3";

    /// <summary>true for biomefilenames files (but not biomefilenamesarchive), .mxml or .exml.</summary>
    public static bool IsBiomeFileNamesFile(string file)
    {
        string name = Path.GetFileName(file).ToLowerInvariant();
        return (name.EndsWith(".exml", StringComparison.Ordinal) || name.EndsWith(".mxml", StringComparison.Ordinal))
            && name.Contains("biomefilename", StringComparison.Ordinal)
            && !name.Contains("biomefilenamesarchive", StringComparison.Ordinal);
    }

    public static SpawnerSettings Read(XDocument document)
    {
        var settings = new SpawnerSettings();
        foreach (XElement biomeFiles in GameXml.DescendantsNamed(document, "BiomeFiles"))
        {
            foreach (XElement planetTypeElement in GameXml.Children(biomeFiles))
            {
                string? name = GameXml.Name(planetTypeElement);
                if (name is not null) // missing in some files from before next
                {
                    settings.PlanetTypes.Add(ReadPlanetType(planetTypeElement, name));
                }
            }
        }

        settings.UniversalTileTypes.AddRange(TileTypesXml.ReadRows(document, "CommonExternalObjectLists"));
        settings.ValidStartPlanets.AddRange(ReadPlanetTypeList(document, "ValidStartPlanetBiome") ?? []);
        settings.ValidPurpleMoons.AddRange(ReadPlanetTypeList(document, "ValidPurpleMoonBiome") ?? DefaultMoonAndGiantPlanetTypes);
        settings.ValidGiantPlanets.AddRange(ReadPlanetTypeList(document, "ValidGiantPlanetBiome") ?? DefaultMoonAndGiantPlanetTypes);
        return settings;
    }

    private static PlanetType ReadPlanetType(XElement planetTypeElement, string name)
    {
        var planetType = new PlanetType(name);
        IEnumerable<XElement> options = GameXml.Descendants(planetTypeElement).Where(p => GameXml.Value(p) == "GcBiomeFileListOption.xml")
            .Concat(GameXml.Descendants(planetTypeElement).Where(p => GameXml.Value(p) == "GcBiomeFileListOption"));
        foreach (XElement option in options)
        {
            if (ReadFileOption(option) is { } fileOption)
            {
                planetType.SubBiomeFiles.Add(fileOption);
            }
        }

        // pre-next files contain filenames without weights or subtypes.
        if (planetType.SubBiomeFiles.Count == 0)
        {
            IEnumerable<XElement> names = GameXml.Descendants(planetTypeElement).Where(p => GameXml.Value(p) == "NMSString0x80.xml")
                .Concat(GameXml.Descendants(planetTypeElement).Where(p => GameXml.Value(p) == "VariableSizeString.xml"));
            foreach (XElement fileName in names)
            {
                foreach (XElement value in GameXml.Children(fileName).Where(child => GameXml.Name(child) == "Value"))
                {
                    planetType.SubBiomeFiles.Add(new SubBiomeFileOption(GameXml.Value(value) ?? "", 1, DefaultSubType, 1));
                }
            }
        }
        return planetType;
    }

    // <Property value="GcBiomeFileListOption"> <Property name="Filename" .../> <Property name="Weight" .../> ...
    private static SubBiomeFileOption? ReadFileOption(XElement option)
    {
        string? filename = null;
        string weight = DefaultWeight;
        string purpleSystemWeight = DefaultPurpleSystemWeight;
        foreach (XElement property in GameXml.Children(option))
        {
            switch (GameXml.Name(property))
            {
                case "Filename":
                    filename = GameXml.Value(property);
                    break;
                case "Weight":
                    weight = GameXml.Value(property) ?? weight;
                    break;
                case "PurpleSystemWeight":
                    purpleSystemWeight = GameXml.Value(property) ?? purpleSystemWeight;
                    break;
            }
        }
        if (filename is null)
        {
            return null; // skip empty entries because the exporter requires a filename.
        }

        // <Property name="SubType"> <Property name="BiomeSubType" value="HighQuality"/>
        string subType = GameXml.Children(option).SelectMany(GameXml.Children)
            .Where(p => GameXml.Name(p) == "BiomeSubType").Select(GameXml.Value).FirstOrDefault() ?? DefaultSubType;

        return new SubBiomeFileOption(filename, NumberText.Parse(weight), subType, NumberText.Parse(purpleSystemWeight));
    }

    // <Property name="ValidStartPlanetBiome"> ... <Property value="GcBiomeType"> <Property name="Biome" value="Lush"/>
    // null if the file has no such list
    private static IReadOnlyList<string>? ReadPlanetTypeList(XDocument document, string listName)
    {
        XElement? list = GameXml.DescendantsNamed(document, listName).FirstOrDefault();
        if (list is null)
        {
            return null;
        }
        IEnumerable<XElement> entries = GameXml.Descendants(list).Where(p => GameXml.Value(p) == "GcBiomeType.xml")
            .Concat(GameXml.Descendants(list).Where(p => GameXml.Value(p) == "GcBiomeType"));
        return entries.Select(entry => GameXml.Value(GameXml.Child(entry, "Biome")
            ?? throw new FormatException($"An entry of {listName} has no 'Biome'.")) ?? "").ToList();
    }
}
