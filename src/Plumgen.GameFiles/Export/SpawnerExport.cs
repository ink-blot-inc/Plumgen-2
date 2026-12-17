using System.Text.RegularExpressions;
using System.Xml.Linq;
using Plumgen.Core.Planets;

namespace Plumgen.GameFiles.Export;

/// <summary>writes the planet index, universal tile types and per-sub-biome assignments for the spawner.</summary>
/// <remarks>
/// each file is a vanilla one with those lists replaced, so everything else in it (weather, colours, terrain) stays the
/// game's.
/// </remarks>
public sealed partial class SpawnerExport
{
    /// <summary>the game's file listing the planet types' sub-biome files and the universal tile types.</summary>
    public const string BiomeFileNamesFile = "metadata/simulation/solarsystem/BIOMES/biomefilenames.MXML";

    // sub-biome paths include the source folder prefix.
    private const string ImportFolderName = "_BIOMES Xmls Folder Goes Here";

    private readonly string _vanillaMxmls;

    /// <param name="vanillaMxmls">the extracted vanilla game files ('_extracted vanilla game files/mxmls').</param>
    public SpawnerExport(string vanillaMxmls)
    {
        _vanillaMxmls = vanillaMxmls;
    }

    // sub-biome files

    /// <summary>
    /// checks whether the installed game provides a source for this sub-biome. custom entries require an imported
    /// file.
    /// </summary>
    public static bool IsVanilla(SubBiome subBiome)
    {
        // normalize case and separators before matching the pattern anywhere in the path.
        string path = subBiome.Filename.ToLowerInvariant().Replace('/', '\\');
        return VanillaSubBiomes.Any(path.Contains);
    }

    /// <summary>maps an imported sub-biome path to its relative mxml path in the spawner export.</summary>
    public static string FileOf(SubBiome subBiome)
    {
        string path = subBiome.Filename;
        if (path.EndsWith(".EXML", StringComparison.Ordinal) || path.EndsWith(".exml", StringComparison.Ordinal))
        {
            path = path[..^5] + ".MXML";
        }
        int at = path.LastIndexOf(ImportFolderName, StringComparison.Ordinal);
        if (at >= 0)
        {
            path = path[(at + ImportFolderName.Length)..];
        }
        return "metadata/simulation/solarsystem/" + Slashes().Replace(path, "/").TrimStart('/');
    }

    [GeneratedRegex(@"[\\/]+")]
    private static partial Regex Slashes();

    /// <summary>
    /// writes the tile assignments for <paramref name="subBiome"/> into a copy of <paramref name="sourceFile"/>.
    /// </summary>
    /// <exception cref="InvalidDataException">the file has no tile type list.</exception>
    public void WriteSubBiome(SubBiome subBiome, string spawnerFolder, string? sourceFile = null)
    {
        string file = FileOf(subBiome);
        sourceFile ??= SafePaths.Inside(_vanillaMxmls, file);
        XDocument document = sourceFile == subBiome.Filename && subBiome.ImportedXml is { } xml
            ? Import.GameXml.Parse(xml, LoadOptions.PreserveWhitespace)
            : LxmlStyleWriter.Load(sourceFile);
        XElement list = ReplaceList(document, "ExternalObjectLists", "SubBiomeTileTypesHeader", sourceFile);
        int index = 0;
        foreach (TileTypeRow row in subBiome.TileTypes)
        {
            // old plumgen versions stored biome paths with spaces: the files have '_'
            list.Add(TileType(index++, row, row.ObjectFiles.Select(objectsFile => objectsFile.Replace(' ', '_')).ToList()));
        }
        LxmlStyleWriter.Save(document, SafePaths.Inside(spawnerFolder, file));
    }

    // biomefilenames

    /// <summary>writes the biomefilenames file into <paramref name="spawnerFolder"/> (the spawner mod's mxml folder).</summary>
    /// <exception cref="InvalidDataException">the vanilla file is missing one of the lists.</exception>
    public void WriteBiomeFileNames(SpawnerSettings spawner, string spawnerFolder)
    {
        string sourceFile = Path.Combine(_vanillaMxmls, BiomeFileNamesFile);
        XDocument document = LxmlStyleWriter.Load(sourceFile);

        XElement planetTypes = ReplaceList(document, "BiomeFiles", "BiomeFilesHeader", sourceFile);
        foreach (PlanetType planetType in spawner.PlanetTypes)
        {
            XElement entry = Element("PlanetType", ("planetType", planetType.Name));
            XElement fileOptions = entry.Elements("Property").First(p => (string?)p.Attribute("name") == "FileOptions");
            int index = 0;
            foreach (SubBiomeFileOption option in planetType.SubBiomeFiles)
            {
                fileOptions.Add(Element("FileListOption", ("index", Index(index++)), ("subType", option.SubType), ("filename", option.Filename),
                    ("weight", NumberText.Format(option.Weight)), ("purpleWeight", NumberText.Format(option.PurpleSystemWeight))));
            }
            planetTypes.Add(entry);
        }

        AddPlanetTypes(document, "ValidStartPlanetBiome", "StartPlanetsHeader", "StartPlanet", spawner.ValidStartPlanets, sourceFile);
        AddPlanetTypes(document, "ValidPurpleMoonBiome", "PurpleMoonsHeader", "PurpleMoon", spawner.ValidPurpleMoons, sourceFile);
        AddPlanetTypes(document, "ValidGiantPlanetBiome", "GiantPlanetsHeader", "GiantPlanet", spawner.ValidGiantPlanets, sourceFile);

        XElement universal = ReplaceList(document, "CommonExternalObjectLists", "UniversalTileTypesHeader", sourceFile);
        int tileIndex = 0;
        foreach (TileTypeRow row in spawner.UniversalTileTypes)
        {
            universal.Add(TileType(tileIndex++, row, row.ObjectFiles));
        }

        LxmlStyleWriter.Save(document, Path.Combine(spawnerFolder, BiomeFileNamesFile));
    }

    private static void AddPlanetTypes(XDocument document, string listName, string header, string template, List<string> planetTypes, string sourceFile)
    {
        XElement list = ReplaceList(document, listName, header, sourceFile);
        int index = 0;
        foreach (string planetType in planetTypes)
        {
            list.Add(Element(template, ("index", Index(index++)), ("biomeType", planetType)));
        }
    }

    // shared

    // replace the first named list with an empty header and return it for population.
    private static XElement ReplaceList(XDocument document, string listName, string header, string sourceFile)
    {
        XElement list = document.Descendants("Property").FirstOrDefault(p => (string?)p.Attribute("name") == listName)
            ?? throw new InvalidDataException($"No '{listName}' list in {sourceFile}: is it the current game's file?");
        XElement empty = LxmlStyleWriter.Parse(ExportTemplates.Text(header));
        list.AddAfterSelf(empty);
        list.Remove();
        return empty;
    }

    // each tile row carries a weight and a list of objects files. the first deep-water or hazard-plant match selects
    // the vanilla row.
    private static XElement TileType(int index, TileTypeRow row, IReadOnlyList<string> objectsFiles)
    {
        string kind = "TileType";
        foreach (string objectsFile in objectsFiles.Select(file => file.ToLowerInvariant()))
        {
            if (objectsFile.Contains("deepwater", StringComparison.Ordinal))
            {
                kind = "TileTypeDeepWater";
                break;
            }
            if (HazardPlants.Any(objectsFile.Contains))
            {
                kind = "TileTypeHazardPlants";
                break;
            }
        }
        XElement entry = Element(kind, ("index", Index(index)), ("weight", NumberText.Format(row.Weight)),
            ("tileType", TrailingNumber().Replace(row.Name, ""))); // "cave2" is the game's "cave"
        XElement options = entry.Elements("Property").First(p => (string?)p.Attribute("name") == "Options");
        foreach (string objectsFile in objectsFiles)
        {
            options.Add(Element("TileTypeOption", ("objectsFile", objectsFile)));
        }
        return entry;
    }

    private static readonly string[] HazardPlants = ["tentacleplant", "sporeventplant", "flytrapplant"];

    [GeneratedRegex(@"\d+$")]
    private static partial Regex TrailingNumber();

    private static string Index(int index) => index.ToString(System.Globalization.CultureInfo.InvariantCulture);

    private static XElement Element(string template, params (string Name, string Value)[] values) =>
        LxmlStyleWriter.Parse(ExportTemplates.Fill(template, values.ToDictionary(v => v.Name, v => v.Value)));

    // vanilla sub-biome paths use lowercase letters and backslashes.
    private static readonly string[] VanillaSubBiomes =
    [
        @"biomes\barren\barrenbigpropsbiome",
        @"biomes\barren\barrenbiome",
        @"biomes\barren\barrencoralbiome",
        @"biomes\barren\barrenhivesbiome",
        @"biomes\barren\barrenhqbiome",
        @"biomes\barren\barreninfestedbiome",
        @"biomes\barren\barrenoceanbiome",
        @"biomes\barren\barrenpeacockbiome",
        @"biomes\barren\barrenrockybiome",
        @"biomes\barren\barrenrockyweirdbiome",
        @"biomes\barren\barrenruinsbiome",
        @"biomes\burnt\burntbiome",
        @"biomes\burnt\burntremix\burntremixbiome",
        @"biomes\dead\deadbigpropsbiome",
        @"biomes\dead\deadbiome",
        @"biomes\dead\deadfrozenbiome",
        @"biomes\dead\deadfrozenweirdbiome",
        @"biomes\dead\deadwaterbiome",
        @"biomes\desolate\desolatebiome",
        @"biomes\floral\floralbiome",
        @"biomes\frozen\frozenbigpropsbiome",
        @"biomes\frozen\frozenbiome",
        @"biomes\frozen\frozenhqbiome",
        @"biomes\frozen\frozeninfestedbiome",
        @"biomes\frozen\frozenislandsbiome",
        @"biomes\frozen\frozenpillarbiome",
        @"biomes\frozen\frozenrockybiome",
        @"biomes\frozen\frozenrockyweirdbiome",
        @"biomes\frozen\frozenruinsbiome",
        @"biomes\gasgiants\gasgiantstandardbiome",
        @"biomes\hugeprops\hugelush\hugelushbiome",
        @"biomes\hugeprops\hugering\hugeringbiome",
        @"biomes\hugeprops\hugerock\hugerockbiome",
        @"biomes\hugeprops\hugescorched\hugescorchbiome",
        @"biomes\hugeprops\hugetoxic\hugetoxicbiome",
        @"biomes\hugeprops\hugeuwplant\hugeuvwplantbiome",
        @"biomes\irradiated\irradiatedbiome",
        @"biomes\irradiated\irradremix\irradremixbiome",
        @"biomes\jungle\junglebiome",
        @"biomes\lava\lavabiome",
        @"biomes\lava\lavaislandsbiome",
        @"biomes\lush\lushbigpropsbiome",
        @"biomes\lush\lushbiome",
        @"biomes\lush\lushbubblesbiome",
        @"biomes\lush\lushhqbiome",
        @"biomes\lush\lushhqtentaclebiome",
        @"biomes\lush\lushinfestedbiome",
        @"biomes\lush\lushrockybiome",
        @"biomes\lush\lushrockyweirdbiome",
        @"biomes\lush\lushroomabiome",
        @"biomes\lush\lushroombbiome",
        @"biomes\lush\lushruinsbiome",
        @"biomes\lush\lushultrabiome",
        @"biomes\noxious\noxiousbiome",
        @"biomes\noxious\noxremix\noxremixbiome",
        @"biomes\radioactive\radioactivebiome",
        @"biomes\radioactive\radioactiveglowbiome",
        @"biomes\radioactive\radioactiveislandsbiome",
        @"biomes\radioactive\radioactiveruinsbiome",
        @"biomes\radioactive\radioactivevariantbbiome",
        @"biomes\radioactive\radiobigpropsbiome",
        @"biomes\radioactive\radioinfestedbiome",
        @"biomes\radioactive\radiospikecrystalsbiome",
        @"biomes\rocky\rockbiome",
        @"biomes\scorched\scorchbigpropsbiome",
        @"biomes\scorched\scorchcoralbiome",
        @"biomes\scorched\scorchedbiome",
        @"biomes\scorched\scorchedruinsbiome",
        @"biomes\scorched\scorchedshieldtreebiome",
        @"biomes\scorched\scorchinfestedbiome",
        @"biomes\scorched\scorchoceanbiome",
        @"biomes\subzero\subzerobiome",
        @"biomes\subzero\subzremix\subzremixbiome",
        @"biomes\swamp\swampbiome",
        @"biomes\swamp\swampislandsbiome",
        @"biomes\toxic\toxicbigpropsbiome",
        @"biomes\toxic\toxicbiome",
        @"biomes\toxic\toxiceggsbiome",
        @"biomes\toxic\toxicinfestedbiome",
        @"biomes\toxic\toxicislandsbiome",
        @"biomes\toxic\toxicoceanbiome",
        @"biomes\toxic\toxicrockybiome",
        @"biomes\toxic\toxicruinsbiome",
        @"biomes\toxic\toxicsporesbiome",
        @"biomes\toxic\toxictentaclesbiome",
        @"biomes\waterworld\waterworldcoralbiome",
        @"biomes\waterworld\waterworldcrystalsbiome",
        @"biomes\waterworld\waterworlddeadfrozenbiome",
        @"biomes\waterworld\waterworldfrozenbiome",
        @"biomes\waterworld\waterworldhotbiome",
        @"biomes\waterworld\waterworldrockybiome",
        @"biomes\weird\beamstone\beamsbiome",
        @"biomes\weird\bonespire\bonespirebiome",
        @"biomes\weird\contour\contourbiome",
        @"biomes\weird\elbubble\elbubblebiome",
        @"biomes\weird\fractalcube\fractcubebiome",
        @"biomes\weird\hexagon\hexagonbiome",
        @"biomes\weird\houdiniprops\houdinipropsbiome",
        @"biomes\weird\hydrogarden\hydrogardenbiome",
        @"biomes\weird\irrishells\irrishellsbiome",
        @"biomes\weird\mstructures\mstructbiome",
        @"biomes\weird\shards\shardsbiome",
        @"biomes\weird\wirecells\wirecellsbiome",
    ];
}
