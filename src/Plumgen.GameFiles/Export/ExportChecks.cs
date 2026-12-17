using System.Text.RegularExpressions;
using Plumgen.Core;
using Plumgen.Core.Biomes;
using Plumgen.Core.Planets;
using Plumgen.GameFiles.Export.HqTrees;

namespace Plumgen.GameFiles.Export;

/// <summary>an export warning the user can override during a manual export.</summary>
/// <param name="Title">the question's title, e.g. "this mod would crash the game".</param>
/// <param name="Message">the whole explanation, asking whether to export anyway.</param>
/// <param name="Summary">one line for the export tab's checklist.</param>
/// <param name="Step">the step where it's fixed (1 or 2).</param>
public sealed record ExportWarning(string Title, string Message, string Summary, int Step)
{
    /// <summary>identifies missing data and crash risks that cause bulk export to skip a mod.</summary>
    public bool Serious => Title != BiomesNotOnAnyPlanet;

    internal const string BiomesNotOnAnyPlanet = "Biomes Not on Any Planet";
}

/// <summary>validates output names, biome references and planet assignments before export.</summary>
public static partial class ExportChecks
{
    /// <summary>minimum number of planet types required to prevent a crash on load.</summary>
    public const int PlanetTypesInGame = 17;

    /// <summary>the default mod names.</summary>
    public const string DefaultBiomesName = "Planets_";

    public const string DefaultSpawnerName = "Spawner_";

    /// <summary>lists missing planet data and empty tile assignments that could crash the game.</summary>
    public static IReadOnlyList<ExportWarning> Warnings(Project project)
    {
        var warnings = new List<ExportWarning>();
        SpawnerSettings spawner = project.Spawner;
        if (spawner.PlanetTypes.Count < PlanetTypesInGame)
        {
            warnings.Add(new ExportWarning("This Mod Would Crash the Game",
                $"This mod has {spawner.PlanetTypes.Count} of the {PlanetTypesInGame} required planet types. It will crash the game.\n\n" +
                "In step 2, choose Reset to Vanilla, then assign your biomes again.\n\nExport anyway?",
                $"Only {spawner.PlanetTypes.Count} of {PlanetTypesInGame} planet types: the Spawner mod will crash your game.", Step: 2));
        }

        string[] emptyRows = spawner.SubBiomes.Where(subBiome => subBiome.TileTypes.Any(row => row.ObjectFiles.Count == 0))
            .Select(subBiome => SpawnerEdits.ShortName(subBiome.Filename).Trim())
            .ToArray();
        if (emptyRows.Length > 0)
        {
            warnings.Add(new ExportWarning("This Mod Would Crash the Game",
                $"Empty tile rows will crash the game. These planet types have empty rows:\n\n{string.Join(", ", emptyRows)}\n\n" +
                "In step 2, add at least one biome to each empty row. To fill them all at once, select biomes and choose Fill empty rows.\n\nExport anyway?",
                $"Tile types without biomes will crash your game: {Shorten(emptyRows)}.", Step: 2));
        }

        var missing = new List<string>();
        if (project.Biomes.Count == 0)
        {
            missing.Add("biomes (step 1 is empty)");
        }
        if (spawner.ValidStartPlanets.Count == 0)
        {
            missing.Add("valid start planets");
        }
        if (spawner.ValidPurpleMoons.Count == 0)
        {
            missing.Add("valid purple moons");
        }
        if (spawner.ValidGiantPlanets.Count == 0)
        {
            missing.Add("valid giant planets");
        }
        if (spawner.UniversalTileTypes.Count == 0)
        {
            missing.Add("universal tile types");
        }
        if (spawner.SubBiomes.Count == 0)
        {
            missing.Add("sub-biome tile types");
        }
        if (missing.Count > 0)
        {
            warnings.Add(new ExportWarning("Missing Data",
                $"The following data is missing: {string.Join(", ", missing)}.\n\nThe mod will crash the game without it.\n\n" +
                "Add missing biomes in step 1. To restore missing planet settings, choose Reset to Vanilla in step 2, then assign your biomes again.\n\nExport anyway?",
                $"Missing: {string.Join(", ", missing)}.", Step: project.Biomes.Count == 0 ? 1 : 2));
        }

        IReadOnlyList<string> unplaced = UnplacedBiomes(project);
        if (unplaced.Count > 0)
        {
            warnings.Add(new ExportWarning(ExportWarning.BiomesNotOnAnyPlanet,
                $"These biomes have no placement, so you won't see them in the game:\n\n{string.Join("\n", unplaced.Take(10))}{(unplaced.Count > 10 ? $"\n...and {unplaced.Count - 10} more" : "")}\n\n" +
                "In step 2, assign them to a tile type or choose Auto-Place.\n\nExport anyway?",
                $"{unplaced.Count} {(unplaced.Count == 1 ? "biome isn't" : "biomes aren't")} on any planet, so {(unplaced.Count == 1 ? "it won't" : "they won't")} appear in game: {Shorten(unplaced)}.",
                Step: 2));
        }
        return warnings;
    }

    /// <summary>
    /// returns the final path segment of each biome absent from both universal and sub-biome tile assignments.
    /// </summary>
    public static IReadOnlyList<string> UnplacedBiomes(Project project) =>
        SpawnerReferences.Unplaced(project)
            .Select(biome => biome.Name[(biome.Name.LastIndexOf('/') + 1)..])
            .ToList();

    // "a, b, c, d, e and 4 more"
    private static string Shorten(IReadOnlyList<string> names, int shown = 5) =>
        names.Count <= shown ? string.Join(", ", names) : $"{string.Join(", ", names.Take(shown))} and {names.Count - shown} more";

    /// <summary>validates a mod or author name as a folder component. reject trailing spaces and periods.</summary>
    public static bool IsValidName(string name) =>
        NameCharacters().IsMatch(name) && !name.EndsWith('.') && !name.EndsWith(' ') && !WindowsDeviceName().IsMatch(name);

    /// <summary>what <see cref="IsValidName"/> allows, for messages: "can only use ...".</summary>
    public const string NameRules =
        "can contain A–Z, a–z, 0–9, spaces, underscores, hyphens and periods. Avoid reserved names like CON or NUL and trailing spaces or periods.";

    // a literal space, not \s: a tab or line break can't be in a folder name
    [GeneratedRegex(@"^[a-zA-Z0-9_. -]+\z")]
    private static partial Regex NameCharacters();

    // con, prn, aux, nul, com1-9, lpt1-9: also with an extension ("nul.txt" is nul too)
    [GeneratedRegex(@"^(CON|PRN|AUX|NUL|COM[0-9¹²³]|LPT[0-9¹²³]|CONIN\$|CONOUT\$) *(\..*)?\z", RegexOptions.IgnoreCase)]
    internal static partial Regex WindowsDeviceName();

    /// <summary>replaces invalid filename characters in batch labels with underscores.</summary>
    public static string NamePart(string folderName) => NotInAName().Replace(folderName, "_");

    public static string WithAuthor(string name, string author) =>
        author.Trim().Length > 0 ? $"{name} by {author}" : name;

    /// <summary>
    /// lists biomes that depend on custom hq tree models. these require the corresponding model files in the export.
    /// </summary>
    public static IReadOnlyList<string> BiomesUsingCustomHqTrees(IEnumerable<Biome> biomes)
    {
        string[] folders = HqTreeSettings.Variants.Select(variant => $"CUSTOMMODELS/{variant.Name}/").ToArray();
        return biomes.Where(biome => biome.AllProps.Any(prop =>
                folders.Any(folder => prop.ModelPath.Replace('\\', '/').ToUpperInvariant().Contains(folder, StringComparison.Ordinal))))
            .Select(biome => biome.Name[(biome.Name.LastIndexOf('/') + 1)..])
            .ToList();
    }

    [GeneratedRegex(@"[^a-zA-Z0-9_\-]")]
    private static partial Regex NotInAName();
}
