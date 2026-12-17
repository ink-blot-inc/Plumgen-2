using Plumgen.Core.Planets;
using Plumgen.GameFiles.Spawner;

namespace Plumgen.GameFiles.Tests.Spawner;

public class SpawnerSettingsFileTests
{
    private static readonly string VanillaSettings = RepoFiles.PathOf("tests", "Fixtures", "Defaults Json", "default_bfn_and_biomes.json");

    [Fact]
    public void Reads_the_vanilla_planet_settings()
    {
        SpawnerSettings settings = SpawnerSettingsFile.Load(VanillaSettings);

        Assert.Equal(17, settings.PlanetTypes.Count);
        PlanetType lush = settings.PlanetTypes[0];
        Assert.Equal("Lush", lush.Name);
        Assert.Equal(
            new SubBiomeFileOption("METADATA/SIMULATION/SOLARSYSTEM/BIOMES/LUSH/LUSHBIOME.MXML", 1, "Standard", 0.5),
            lush.SubBiomeFiles[0]);

        TileTypeRow cave = settings.UniversalTileTypes[0];
        Assert.Equal(("Cave", 1.0), (cave.Name, cave.Weight));
        Assert.Equal(3, cave.ObjectFiles.Count);

        Assert.Equal(["Toxic", "Scorched"], settings.ValidStartPlanets.Take(2));
        Assert.Equal(13, settings.ValidPurpleMoons.Count);
        Assert.Equal(13, settings.ValidGiantPlanets.Count);

        Assert.Equal(103, settings.SubBiomes.Count);
        SubBiome first = settings.SubBiomes[0];
        Assert.Equal(@"_BIOMES Xmls Folder Goes Here\BIOMES\barren\barrenbigpropsbiome.MXML", first.Filename);
        Assert.Equal(["Base", "Base2", "Base3", "Base4"], first.TileTypes.Select(row => row.Name));
        Assert.Empty(first.TileTypes[0].ObjectFiles);
    }

    [Theory]
    [InlineData("default_bfn_and_biomes.json")]
    [InlineData("default_bfn_and_biomes_unused_full.json")]
    public void Saving_gives_back_exactly_the_same_file(string fileName)
    {
        // fixtures written by plumgen 1.
        string original = RepoFiles.PathOf("tests", "Fixtures", "Defaults Json", fileName);
        using var folder = new TemporaryFolder();
        string path = folder.File(fileName);

        SpawnerSettingsFile.Save(SpawnerSettingsFile.Load(original), path);

        SameText.AssertFilesEqual(original, path);
    }
}
