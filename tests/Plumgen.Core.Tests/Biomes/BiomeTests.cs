using Plumgen.Core.Biomes;

namespace Plumgen.Core.Tests.Biomes;

public class BiomeTests
{
    private static Prop PropWithModel(string model) => new() { ModelPath = model, Placement = "GRASS" };

    [Fact]
    public void Each_category_has_its_own_list()
    {
        var biome = new Biome("BIOMES/PLUMGENT1/BIOME_1");

        biome.PropsIn(PropCategory.Landmarks).Add(PropWithModel("TREE"));

        Assert.Single(biome.Landmarks);
        Assert.Empty(biome.Objects);
    }

    [Fact]
    public void All_props_are_listed_in_the_games_order()
    {
        var biome = new Biome("test");
        biome.DetailObjects.Add(PropWithModel("GRASS"));
        biome.DistantObjects.Add(PropWithModel("BIG TREE"));
        biome.Objects.Add(PropWithModel("BUSH"));

        Assert.Equal(["BIG TREE", "BUSH", "GRASS"], biome.AllProps.Select(p => p.ModelPath));
    }

    [Fact]
    public void Biomes_with_the_same_name_and_props_have_the_same_content()
    {
        var first = new Biome("test");
        var second = new Biome("test");
        first.Objects.Add(PropWithModel("BUSH"));
        second.Objects.Add(PropWithModel("BUSH"));

        Assert.True(first.HasSameContentAs(second));

        second.Objects.Add(PropWithModel("ROCK"));
        Assert.False(first.HasSameContentAs(second));
    }
}
