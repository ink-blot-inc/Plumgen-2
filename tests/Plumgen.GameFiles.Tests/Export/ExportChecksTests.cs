using Plumgen.Core;
using Plumgen.Core.Biomes;
using Plumgen.Core.Planets;
using Plumgen.GameFiles.Export;
using Plumgen.GameFiles.GameData;

namespace Plumgen.GameFiles.Tests.Export;

public class ExportChecksTests
{
    // assign a biome to every vanilla tile row to avoid unrelated warnings.
    private static Project Ready()
    {
        var project = new Project { Spawner = VanillaSpawner.Load() };
        project.Biomes.Add(new Biome("Biomes/My Mod/Biome 1"));
        foreach (TileTypeRow row in project.Spawner.SubBiomes.SelectMany(subBiome => subBiome.TileTypes).Where(row => row.ObjectFiles.Count == 0))
        {
            row.ObjectFiles.Add(SpawnerReferences.PathOf("Biomes/My Mod/Biome 1"));
        }
        return project;
    }

    [Fact]
    public void A_ready_project_has_no_warnings() => Assert.Empty(ExportChecks.Warnings(Ready()));

    [Fact]
    public void The_vanilla_settings_have_tile_types_without_biomes()
    {
        var project = new Project { Spawner = VanillaSpawner.Load() };
        project.Biomes.Add(new Biome("Biomes/My Mod/Biome 1"));

        ExportWarning warning = ExportChecks.Warnings(project)[0];

        Assert.Contains("Barrenbigprops, ", warning.Message, StringComparison.Ordinal);
        Assert.Contains("will crash the game", warning.Message, StringComparison.Ordinal);
        Assert.Contains("Fill empty rows", warning.Message, StringComparison.Ordinal);
        Assert.StartsWith("Tile types without biomes will crash your game: Barrenbigprops, ", warning.Summary, StringComparison.Ordinal);
        Assert.EndsWith(" more.", warning.Summary, StringComparison.Ordinal);
        Assert.Equal(2, warning.Step);
    }

    [Fact]
    public void Biomes_on_no_planet_are_warned_about()
    {
        Project project = Ready();
        project.Biomes.Add(new Biome("Biomes/My Mod/Lonely"));

        ExportWarning warning = Assert.Single(ExportChecks.Warnings(project));

        Assert.Equal(["Lonely"], ExportChecks.UnplacedBiomes(project));
        Assert.Equal("Biomes Not on Any Planet", warning.Title);
        Assert.Equal("1 biome isn't on any planet, so it won't appear in game: Lonely.", warning.Summary);

        // on a universal tile type is on a planet too
        project.Spawner.UniversalTileTypes[0].ObjectFiles.Add(SpawnerReferences.PathOf("Biomes/My Mod/Lonely"));
        Assert.Empty(ExportChecks.Warnings(project));
    }

    [Fact]
    public void Too_few_planet_types_and_missing_data_are_warned_about()
    {
        Project project = Ready();
        project.Spawner.PlanetTypes.RemoveAt(0);
        project.Biomes.Clear();
        project.Spawner.ValidStartPlanets.Clear();
        project.Spawner.UniversalTileTypes.Clear();

        IReadOnlyList<ExportWarning> warnings = ExportChecks.Warnings(project);

        Assert.Equal(2, warnings.Count);
        Assert.Contains("16 of the 17 required planet types. It will crash the game.", warnings[0].Message, StringComparison.Ordinal);
        Assert.Equal("Missing Data", warnings[1].Title);
        Assert.Contains("missing: biomes (step 1 is empty), valid start planets, universal tile types.", warnings[1].Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Planets_", true)]
    [InlineData("My Mod-2.1", true)]
    [InlineData("", false)]
    [InlineData("a/b", false)]
    [InlineData("Ünïcode", false)]
    [InlineData("..", false)]           // another folder: the export's own
    [InlineData("My Mod.", false)]      // windows drops a trailing dot or space
    [InlineData("My Mod ", false)]
    [InlineData("two\nlines", false)]  // a line break isn't a space
    [InlineData("NUL", false)]          // names windows keeps for devices
    [InlineData("com1", false)]
    [InlineData("CON.mod", false)]
    [InlineData("CONSOLE", true)]
    public void Names_use_letters_numbers_spaces_and_a_few_signs(string name, bool valid) => Assert.Equal(valid, ExportChecks.IsValidName(name));

    [Theory]
    [InlineData("Planets_", "Me", "Planets_ by Me")]
    [InlineData("Planets_", "", "Planets_")]
    [InlineData("Planets_", "  ", "Planets_")]
    public void The_author_is_added_to_the_names(string name, string author, string expected) =>
        Assert.Equal(expected, ExportChecks.WithAuthor(name, author));

    [Fact]
    public void Biomes_using_custom_HQ_trees_are_found()
    {
        var plain = new Biome("Biomes/Mod/Plain");
        plain.Landmarks.Add(new Prop { ModelPath = "MODELS/PLANETS/BIOMES/HQLUSH/HQTREES/HQTREEREF.SCENE.MBIN", Placement = "FLORACLUMP" });
        var prism = new Biome("Biomes/Mod/Prism");
        prism.DistantObjects.Add(new Prop { ModelPath = @"customModels\trees_PRISM\MODELS\PLANETS\BIOMES\HQLUSH\HQTREES\HQTREEREF.SCENE.MBIN", Placement = "FLORACLUMP" });

        Assert.Equal(["Prism"], ExportChecks.BiomesUsingCustomHqTrees([plain, prism]));
    }
}
