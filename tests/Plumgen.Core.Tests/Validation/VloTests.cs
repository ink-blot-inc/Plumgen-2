using Plumgen.Core.Biomes;
using Plumgen.Core.Common;
using Plumgen.Core.Preview;
using Plumgen.Core.Validation;

namespace Plumgen.Core.Tests.Validation;

public class VloTests
{
    private const string Root = "MODELS/PLANETS/BIOMES/";
    private static readonly Prop Tree = new()
    {
        ModelPath = Root + "COMMON/TREES/MEDIUMTREE1.SCENE.MBIN", Placement = "FLORACLUMP",
        MinScale = 1, MaxScale = 2, MinScaleY = 1, MaxScaleY = 1,
        FlatDensity = 0.01, SlopeDensity = 0.004, Coverage = 0.3,
    };

    private static readonly Prop Rock = Tree with
    {
        ModelPath = Root + "LARGE/BIGROCK.SCENE.MBIN", Placement = "ROCKCLUMP", MaxScale = 1,
        FlatDensity = 0.009, SlopeDensity = 0.0045,
    };

    private static readonly Prop Grass = Tree with
    {
        ModelPath = Root + "COMMON/GRASS/CROSSGRASS.SCENE.MBIN", Placement = "FOREST",
        FlatDensity = 0.04, SlopeDensity = 0.02, MaxScale = 1,
    };

    private static PreviewReference Models(ModelSize? rock = null) => new(
        new Dictionary<string, ModelSize>
        {
            [PreviewReference.ModelKey(Tree.ModelPath)] = new(3, 4, 20000, 0, 0),
            [PreviewReference.ModelKey(Rock.ModelPath)] = rock ?? new(0.5, 0.4, 500, 0, 0),
            [PreviewReference.ModelKey(Grass.ModelPath)] = new(0.4, 0.3, 500, 0, 0),
        }, [], new Dictionary<string, double>());

    private static ValidationReport Apply(Biome biome, double multiplier = 10, ModelSize? rock = null, params string[] extra)
    {
        var settings = new ValidationSettings(new Dictionary<string, double> { ["giant_trees.tree"] = 100 });
        return new BiomeValidator(new PythonRandom(10), settings, multiplier, Models(rock))
            .Validate([biome], new HashSet<string>(extra) { ValidationOptions.Vlo }, null, _ => []);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2.5)]
    [InlineData(4)]
    [InlineData(10)]
    public void Small_far_models_can_grow_to_the_requested_size(double factor)
    {
        var biome = new Biome("Forest");
        biome.DistantObjects.Add(Tree);
        biome.Landmarks.Add(Tree with { ModelPath = Tree.ModelPath.ToLowerInvariant().Replace('/', '\\').Replace(".mbin", ".mxml") });
        var report = Apply(biome, factor);

        foreach (Prop p in biome.AllProps)
        {
            Assert.Equal(factor, p.MinScale);
            Assert.Equal(2 * factor, p.MaxScale);
            Assert.Equal(PropNumbers.Round(Tree.FlatDensity / Math.Sqrt(factor)), p.FlatDensity);
            Assert.Equal(PropNumbers.Round(Tree.SlopeDensity / Math.Sqrt(factor)), p.SlopeDensity);
            Assert.Equal(Tree.Coverage, p.Coverage);
        }
        Assert.Equal(factor == 1 ? 0 : 2, report.Counts.Sum(entry => entry.Count));
    }

    [Fact]
    public void Far_limits_consider_measured_height_vertical_stretch_and_draw_distance()
    {
        var biome = new Biome("Forest");
        var tall = Tree with { MaxScale = 10, MaxScaleY = 2 };
        biome.Landmarks.Add(tall);
        biome.DistantObjects.Add(tall);
        biome.Landmarks.Add(tall with { MaxScaleY = 4 });
        Apply(biome);

        Assert.InRange(biome.Landmarks[0].MaxScale, 11, 19.99);
        Assert.InRange(biome.DistantObjects[0].MaxScale, 40, 59.99);
        Assert.Equal(10, biome.Landmarks[1].MaxScale);
    }

    [Theory]
    [InlineData(PropCategory.Objects)]
    [InlineData(PropCategory.DetailObjects)]
    public void Sparse_near_models_can_triple_without_increasing_ground_cover(PropCategory category)
    {
        var biome = new Biome("Rocky");
        var list = biome.PropsIn(category);
        list.AddRange([Rock, Grass]);
        Apply(biome);
        Assert.Equal(Rock with { MinScale = 3, MaxScale = 3, FlatDensity = 0.001, SlopeDensity = 0.0005 }, list[0]);
        Assert.Equal(Grass, list[1]);
    }

    [Fact]
    public void The_sparser_terrain_type_can_limit_thinning_per_list()
    {
        var biome = new Biome("Rocky");
        biome.Objects.AddRange([Rock, Grass with { SlopeDensity = 0 }]);
        biome.DetailObjects.AddRange([Rock, Grass with { FlatDensity = 0.0001 }]);
        Apply(biome);
        Assert.InRange(biome.Objects[0].SlopeDensity, 0.00337, 0.00338);
        Assert.InRange(biome.Objects[0].MaxScale, 1.154, 1.155);
        Assert.InRange(biome.DetailObjects[0].FlatDensity, 0.00672, 0.00674);
    }

    [Fact]
    public void Shared_placement_counts_dense_ground_cover_across_both_near_lists()
    {
        var biome = new Biome("Rocky");
        biome.Objects.AddRange([Rock, Grass]);
        biome.DetailObjects.Add(Grass with { Placement = "rockclump", FlatDensity = 5 });
        Assert.False(Apply(biome).ChangedAnything);
    }

    [Theory]
    [InlineData(0.5, 0.4, 128, 0, 0)]
    [InlineData(0.5, 0.4, 500, 1, 0)]
    [InlineData(0.5, 0.4, 500, 0, 1)]
    [InlineData(0.5, 0, 500, 0, 0)]
    [InlineData(0.5, 1.6, 500, 0, 0)]
    [InlineData(4, 0.4, 500, 0, 0)]
    [InlineData(0.5, double.NaN, 500, 0, 0)]
    public void Near_models_need_valid_dimensions_enough_detail_and_room_to_grow(
        double width, double height, double triangles, double lights, double emitters)
    {
        var biome = new Biome("Rocky");
        biome.Objects.Add(Rock);
        biome.DetailObjects.Add(Rock);
        Assert.False(Apply(biome, 10, new(width, height, triangles, lights, emitters)).ChangedAnything);
    }

    [Fact]
    public void Protected_and_unknown_props_are_skipped()
    {
        var biome = new Biome("Rocky");
        biome.Landmarks.AddRange([
            Grass, Rock with { Placement = "GRASS" }, Rock with { ModelPath = Root + "CUSTOM.SCENE.MBIN" },
            Rock with { Type = PropType.Single }, Rock with { IsFloatingIsland = true },
            Rock with { FlatDensity = 0 }, Rock with { Coverage = 0 }, Rock with { SlopeDensity = 0.1 },
            Rock with { MinScale = 2 }, Rock with { MaxScaleY = 0 },
        ]);
        biome.Objects.Add(Rock with { Coverage = 0.36 });
        Assert.False(Apply(biome).ChangedAnything);
    }

    [Fact]
    public void Vlo_respects_moved_grass_and_required_fixes_and_does_not_stack_tree_growth_or_density()
    {
        var biome = new Biome("Forest");
        biome.Landmarks.Add(Tree with { MinScale = 0.2, MaxScale = 0.4, FlatDensity = 0.002 });
        biome.Landmarks.Add(Grass);
        biome.Objects.Add(Tree with { ModelPath = "CRYSTALTINY.SCENE.MBIN", DestroyedByPlayerShip = false });
        Apply(biome, 6, null, "move_far_grass", "bigger_small_trees", "giant_trees", "increase_density");

        Assert.Equal(2.4, biome.Landmarks.Single().MaxScale);
        Assert.Equal(0.00082, biome.Landmarks.Single().FlatDensity);
        Assert.Equal(Grass.MaxScale, biome.DetailObjects.Single().MaxScale);
        Assert.True(biome.Objects.Single().DestroyedByPlayerShip);
        Assert.Equal(0, biome.Objects.Single().FlatDensity);
    }

    [Fact]
    public void Constrain_can_still_cap_enlarged_objects()
    {
        var biome = new Biome("Forest");
        biome.Objects.Add(Rock with { Placement = "FLORACLUMP", MaxScale = 3, FlatDensity = 0.06 });
        Apply(biome, 10, new(0.2, 0.2, 500, 0, 0), "constrain_Objects");
        Assert.Equal(3, biome.Objects.Single().MaxScale);
        Assert.Equal(2.25, biome.Objects.Single().MinScale);
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(0.99)]
    [InlineData(10.01)]
    public void Rejects_invalid_multipliers(double value) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new BiomeValidator(new PythonRandom(1), ValidationSettings.Defaults, value));
}
