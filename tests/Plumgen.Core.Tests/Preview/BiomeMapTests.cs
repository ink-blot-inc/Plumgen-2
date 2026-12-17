using Plumgen.Core.Biomes;
using Plumgen.Core.Preview;

namespace Plumgen.Core.Tests.Preview;

public class BiomeMapTests
{
    private static readonly PropCategory[] Lists = [PropCategory.DistantObjects, PropCategory.Landmarks, PropCategory.Objects];

    private static Biome Forest(double coverage = 0.3, double density = 0.05, string placement = "FOREST")
    {
        var biome = new Biome("Biomes/Test/Forest");
        biome.Landmarks.Add(new Prop
        {
            ModelPath = "MODELS/PLANETS/BIOMES/LUSH/TREE.SCENE.MBIN",
            Placement = placement,
            Coverage = coverage,
            FlatDensity = density,
            MinScale = 1,
            MaxScale = 2,
        });
        return biome;
    }

    [Fact]
    public void The_same_biome_always_gives_the_same_map()
    {
        MapResult first = BiomeMap.Simulate(Forest(), PreviewReference.Empty, 120, Lists, 1);
        MapResult second = BiomeMap.Simulate(Forest(), PreviewReference.Empty, 120, Lists, 1);

        Assert.NotEmpty(first.Dots);
        Assert.Equal(first.Dots, second.Dots);
    }

    [Fact]
    public void About_density_x_covered_ground_props_stand_inside_the_square()
    {
        MapResult map = BiomeMap.Simulate(Forest(coverage: 0.3, density: 0.05), PreviewReference.Empty, 120, Lists, 1);

        // 0.05 per m² on 30% of 120 x 120 m: about 216
        Assert.InRange(map.Counts[PropCategory.Landmarks], 205, 227);
        Assert.InRange(map.Dots.Count, 180, 250);
        Assert.All(map.Dots, dot => Assert.True(dot.X is >= 0 and <= 120 && dot.Y is >= 0 and <= 120));
        Assert.All(map.Dots, dot => Assert.InRange(dot.Diameter, 4.0, 8.0)); // unknown model: 4 m x scale 1-2
        Assert.Equal(map.Dots.OrderBy(dot => dot.Height), map.Dots); // short ones first
    }

    [Fact]
    public void An_unknown_placement_spawns_nothing_and_says_so()
    {
        MapResult map = BiomeMap.Simulate(Forest(placement: "FORESTX"), PreviewReference.Empty, 120, Lists, 1);

        Assert.Empty(map.Dots);
        Assert.Equal("TREE: placement FORESTX isn't one the game knows: spawns nothing", Assert.Single(map.Notes));
    }

    [Fact]
    public void Too_many_props_are_drawn_as_a_sample_but_counted_in_full()
    {
        MapResult map = BiomeMap.Simulate(Forest(coverage: 1, density: 2), PreviewReference.Empty, 120, Lists, 1);

        Assert.Equal(28800, map.Counts[PropCategory.Landmarks]);
        Assert.True(map.Sample < 1);
        Assert.InRange(map.Dots.Count, BiomeMap.MaxDots - 200, BiomeMap.MaxDots + 200);
    }
}
