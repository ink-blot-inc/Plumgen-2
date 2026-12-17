using System.Text.Json;
using Plumgen.Core.Biomes;
using Plumgen.Core.Planets;
using Plumgen.GameFiles.GameData;
using Plumgen.GameFiles.Presets;

namespace Plumgen.GameFiles.Tests.Planets;

/// <summary>step 2's edits to the planet settings, and the vanilla settings built into plumgen.</summary>
public class SpawnerEditsTests
{
    private static readonly Lazy<JsonElement> Expected = new(() =>
        JsonDocument.Parse(File.ReadAllText(TestData.PathOf("AutoPlace", "expected-autoplace.json"))).RootElement);

    public static TheoryData<int> Cases()
    {
        var cases = new TheoryData<int>();
        for (int i = 0; i < Expected.Value.GetArrayLength(); i++)
        {
            cases.Add(i);
        }
        return cases;
    }

    // test several names for each preset against the vanilla planet settings.
    [Theory]
    [MemberData(nameof(Cases))]
    public void Auto_Place_puts_a_biome_on_the_same_planet_types_as_the_Python_app(int index)
    {
        JsonElement expected = Expected.Value[index];
        Biome biome = BiomePresetFile.Load(RepoFiles.PathOf("Content", "_Presets", expected.GetProperty("preset").GetString()!));
        biome.Name = expected.GetProperty("name").GetString()!;
        SpawnerSettings spawner = VanillaSpawner.Load();

        AutoPlaceResult result = SpawnerEdits.AutoPlace(spawner, [biome]);

        Assert.Equal(expected.GetProperty("words").EnumerateArray().Select(w => w.GetString()), BiomeTags.PlacementWords(biome).Order(StringComparer.Ordinal));
        string path = SpawnerReferences.PathOf(biome.Name);
        string[] placedOn = spawner.SubBiomes.Where(sub => sub.TileTypes[0].ObjectFiles.Contains(path)).Select(sub => sub.Filename).ToArray();
        Assert.Equal(expected.GetProperty("sub_biomes").EnumerateArray().Select(s => s.GetString()), placedOn);
        Assert.Equal(placedOn.Length, result.Added);
        Assert.Equal(placedOn.Length == 0 ? [biome.Name.Split('/')[^1]] : [], result.Unplaced);
    }

    [Fact]
    public void The_vanilla_settings_are_built_in()
    {
        SpawnerSettings vanilla = VanillaSpawner.Load();

        Assert.Equal(17, vanilla.PlanetTypes.Count);
        Assert.Equal(103, vanilla.SubBiomes.Count);
        Assert.Equal(["Cave", "Underwater", "Mountain", "Cave2", "Underwater2"], vanilla.UniversalTileTypes.Select(row => row.Name));
        Assert.Equal(["Toxic", "Scorched", "Radioactive", "Frozen"], vanilla.ValidStartPlanets);
        Assert.NotSame(vanilla.SubBiomes[0], VanillaSpawner.Load().SubBiomes[0]); // a new copy every time
    }

    [Fact]
    public void Add_ALL_puts_every_biome_on_every_planet_type_once()
    {
        SpawnerSettings spawner = VanillaSpawner.Load();
        Biome[] biomes = [new("Biomes/My Mod/Biome 1"), new("Biomes/My Mod/Biome 2")];

        Assert.Equal(2 * 103, SpawnerEdits.AddAll(spawner, biomes));
        Assert.Equal(0, SpawnerEdits.AddAll(spawner, biomes)); // not twice
        Assert.Contains("METADATA/SIMULATION/SOLARSYSTEM/BIOMES/MY_MOD/BIOME_1.MBIN", spawner.SubBiomes[50].TileTypes[0].ObjectFiles);
    }

    [Fact]
    public void Add_all_preserves_each_rows_order_and_skips_equivalent_imported_paths()
    {
        var spawner = new SpawnerSettings();
        var first = new TileTypeRow("Base", 1);
        var extra = new TileTypeRow("Cave", 1);
        var second = new TileTypeRow("Base", 1);
        spawner.SubBiomes.Add(new SubBiome("A") { TileTypes = { first, extra } });
        spawner.SubBiomes.Add(new SubBiome("B") { TileTypes = { second } });
        spawner.SubBiomes.Add(new SubBiome("Empty"));
        const string imported = @"metadata\simulation\solarsystem\biomes\my mod\biome 1.mbin";
        first.ObjectFiles.AddRange(["vanilla.MBIN", imported]);
        Biome[] biomes = [new("Biomes/My Mod/Biome 1"), new(@"BIOMES\MY_MOD\Biome_1"), new("Biomes/Forest")];
        string forest = SpawnerReferences.PathOf("Biomes/Forest");

        Assert.Equal(3, SpawnerEdits.AddAll(spawner, biomes));
        Assert.Equal(0, SpawnerEdits.AddAll(spawner, biomes));
        Assert.Equal(["vanilla.MBIN", imported, forest], first.ObjectFiles);
        Assert.Equal([SpawnerReferences.PathOf(biomes[0].Name), forest], second.ObjectFiles);
        Assert.Empty(extra.ObjectFiles);
    }

    [Fact]
    public void Paths_that_mean_the_same_file_are_not_added_twice()
    {
        var row = new TileTypeRow("Base", 1);
        row.ObjectFiles.Add(@"METADATA\SIMULATION\SOLARSYSTEM\BIOMES\my_mod\biome_1.MBIN");

        Assert.Equal(0, SpawnerEdits.AddBiomes(row, [new Biome("Biomes/My Mod/Biome 1")]));
    }

    [Theory]
    [InlineData("Cave3 0.5", "Cave3", 0.5)]
    [InlineData("Base2 1", "Base2", 1)]
    [InlineData("Cave 0.5", null, 0)] // no number
    [InlineData("Cave3 -1", null, 0)]
    [InlineData("Cave3 0.5x", null, 0)]
    public void A_new_tile_type_is_typed_as_name_number_space_weight(string text, string? name, double weight)
    {
        TileTypeRow? row = SpawnerEdits.ParseTileType(text);

        Assert.Equal(name, row?.Name);
        if (row is not null)
        {
            Assert.Equal(weight, row.Weight);
        }
    }

    [Theory]
    [InlineData("0.16", 0.16)]
    [InlineData("1", 1.0)]
    [InlineData("-1", null)]
    [InlineData(".5", null)]
    [InlineData("1e3", null)]
    public void Weights_are_numbers_of_0_or_more(string text, double? expected) => Assert.Equal(expected, SpawnerEdits.ParseWeight(text));

    [Fact]
    public void Sub_biome_files_are_shown_like_in_the_Python_app()
    {
        const string File = @"_BIOMES Xmls Folder Goes Here\BIOMES\barren\barrencoralbiome.MXML";

        Assert.Equal("Biomes / Barren / Barrencoralbiome", SpawnerEdits.DisplayPath(File));
        Assert.Equal("Barrencoral", SpawnerEdits.ShortName(File));
    }

    [Fact]
    public void Missing_settings_are_filled_in_and_the_rest_kept()
    {
        var spawner = new SpawnerSettings();
        spawner.UniversalTileTypes.Add(new TileTypeRow("Cave", 1));
        spawner.ValidStartPlanets.Add("Lush");
        Assert.Equal(["biome weights per planet type", "sub-biome tile types"], SpawnerEdits.Missing(spawner));

        SpawnerEdits.FillMissing(spawner, VanillaSpawner.Load());

        Assert.Empty(SpawnerEdits.Missing(spawner));
        Assert.Equal("Cave", spawner.UniversalTileTypes.Single().Name); // kept
        Assert.Equal(["Toxic", "Scorched", "Radioactive", "Frozen"], spawner.ValidStartPlanets); // always restore these lists from vanilla data.

        SpawnerEdits.ReplaceAll(spawner, VanillaSpawner.Load());
        Assert.Equal(5, spawner.UniversalTileTypes.Count);
    }
}
