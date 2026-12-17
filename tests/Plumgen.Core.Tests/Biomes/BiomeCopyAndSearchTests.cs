using Plumgen.Core.Biomes;

namespace Plumgen.Core.Tests.Biomes;

public class BiomeCopyAndSearchTests
{
    private static Biome Lava()
    {
        var biome = new Biome("Biomes/Lava/Lavaobjectsfull");
        biome.Landmarks.Add(new Prop { ModelPath = "MODELS/PLANETS/BIOMES/LAVA/LARGEPROPS/LARGEVOLCANO.SCENE.MBIN", Placement = "ROCKCLUMP" });
        biome.DetailObjects.Add(new Prop { ModelPath = "MODELS/PLANETS/BIOMES/COMMON/GRASS/NEWCROSSGRASS.SCENE.MBIN", Placement = "GRASS" });
        return biome;
    }

    [Fact]
    public void A_copy_has_the_same_props_but_its_own_lists()
    {
        Biome lava = Lava();

        Biome copy = lava.Copy("Biomes/Lava/Lavaobjectsfull_Copy");
        copy.Landmarks.Clear();

        Assert.Equal("Biomes/Lava/Lavaobjectsfull_Copy", copy.Name);
        Assert.Equal(lava.DetailObjects, copy.DetailObjects);
        Assert.Single(lava.Landmarks); // changing the copy's lists doesn't change the original
    }

    [Theory]
    [InlineData("volcano", true)]
    [InlineData(" GRASS ", true)]
    [InlineData("Lava/LargeProps", true)]
    [InlineData("tree", false)]
    public void Search_looks_for_the_text_in_the_props_model_paths(string search, bool found) =>
        Assert.Equal(found, Lava().HasModelContaining(search));
}
