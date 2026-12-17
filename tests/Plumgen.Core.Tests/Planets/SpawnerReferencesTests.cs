using Plumgen.Core.Planets;

namespace Plumgen.Core.Tests.Planets;

public class SpawnerReferencesTests
{
    [Fact]
    public void The_spawner_path_of_a_biome_is_its_file_in_the_game()
    {
        Assert.Equal("METADATA/SIMULATION/SOLARSYSTEM/BIOMES/MY_MOD/BIOME_1.MBIN", SpawnerReferences.PathOf("Biomes/My Mod/Biome 1"));
    }

    [Fact]
    public void Counts_and_renames_every_use_of_a_biome_ignoring_case_slashes_and_spaces()
    {
        string old = SpawnerReferences.PathOf("Biomes/Lush/Biome 1");
        var spawner = new SpawnerSettings();
        var universal = new TileTypeRow("Grass", 1);
        universal.ObjectFiles.AddRange([old, "METADATA/SIMULATION/SOLARSYSTEM/BIOMES/LUSH/OTHER.MBIN"]);
        spawner.UniversalTileTypes.Add(universal);
        var subBiome = new SubBiome("lushbiome.MXML");
        var row = new TileTypeRow("Grass", 1);
        row.ObjectFiles.AddRange(["metadata\\simulation\\solarsystem\\biomes\\lush\\BIOME 1.MBIN", old]);
        subBiome.TileTypes.Add(row);
        spawner.SubBiomes.Add(subBiome);

        Assert.Equal((2, 1), SpawnerReferences.Count(spawner, old));

        string renamed = SpawnerReferences.PathOf("Biomes/Lush/Meadow");
        SpawnerReferences.Rename(spawner, old, renamed);

        Assert.Equal((0, 0), SpawnerReferences.Count(spawner, old));
        Assert.Equal((2, 1), SpawnerReferences.Count(spawner, renamed));
        Assert.Equal("METADATA/SIMULATION/SOLARSYSTEM/BIOMES/LUSH/OTHER.MBIN", universal.ObjectFiles[1]);
    }

    [Fact]
    public void Many_renames_at_once_dont_mix_up_swapped_names()
    {
        // one after the other, a -> b then b -> a would turn both into a
        var spawner = new SpawnerSettings();
        var row = new TileTypeRow("Base", 1);
        row.ObjectFiles.AddRange([SpawnerReferences.PathOf("Biomes/A"), SpawnerReferences.PathOf("Biomes/B"), "metadata\\simulation\\solarsystem\\biomes\\a.mbin"]);
        var subBiome = new SubBiome("X");
        subBiome.TileTypes.Add(row);
        spawner.SubBiomes.Add(subBiome);

        int changed = SpawnerReferences.RenameMany(spawner, new Dictionary<string, string>
        {
            [SpawnerReferences.PathOf("Biomes/A")] = SpawnerReferences.PathOf("Biomes/B"),
            [SpawnerReferences.PathOf("Biomes/B")] = SpawnerReferences.PathOf("Biomes/A"),
        });

        Assert.Equal(3, changed); // the third is a too, written another way
        Assert.Equal([SpawnerReferences.PathOf("Biomes/B"), SpawnerReferences.PathOf("Biomes/A"), SpawnerReferences.PathOf("Biomes/B")], row.ObjectFiles);
    }
}
