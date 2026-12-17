using Plumgen.Core.Biomes;
using Plumgen.Core.Editing;

namespace Plumgen.Core.Tests.Editing;

public class BulkChangeTests
{
    private static PropAttribute Attribute(string name) => PropAttribute.All.Single(a => a.Name == name);

    private static Prop NewProp(double maxScale, double maxAngle) =>
        new() { ModelPath = "ROCK.SCENE.MBIN", Placement = "ROCKCLUMP", MaxScale = maxScale, MaxAngle = maxAngle };

    private static Biome NewBiome()
    {
        var biome = new Biome("B");
        biome.Landmarks.AddRange([NewProp(1.5, 40), NewProp(0.25, 10)]);
        biome.DetailObjects.Add(NewProp(0.8, 30));
        return biome;
    }

    private static BulkChange Read(string attribute, string typed)
    {
        Assert.True(BulkChange.TryFromValueBox(Attribute(attribute), typed, NewProp(1, 1), out BulkChange? change, out string? error), error);
        return change;
    }

    [Fact]
    public void A_value_is_set_on_every_prop_of_the_chosen_lists()
    {
        Biome biome = NewBiome();
        BulkChange change = Read("MaxScale", "2");

        int changed = change.ApplyTo([biome], [PropCategory.Landmarks]);

        Assert.Equal(2, changed);
        Assert.Equal([2.0, 2.0], biome.Landmarks.Select(prop => prop.MaxScale));
        Assert.Equal(0.8, biome.DetailObjects[0].MaxScale); // not a chosen list
        Assert.Equal("set to 2", change.Summary);
    }

    [Fact]
    public void a_times_b_multiplies_every_value_by_b()
    {
        Biome biome = NewBiome();

        Read("MaxScale", "1*2").ApplyTo([biome], [PropCategory.Landmarks, PropCategory.DetailObjects]);
        Read("MaxAngle", "5*3").ApplyTo([biome], [PropCategory.Landmarks]);

        Assert.Equal([3.0, 0.5], biome.Landmarks.Select(prop => prop.MaxScale));
        Assert.Equal(1.6, biome.DetailObjects[0].MaxScale);
        Assert.Equal([120.0, 30.0], biome.Landmarks.Select(prop => prop.MaxAngle));
        Assert.Equal("multiplied by 2", Read("MaxScale", "1*2").Summary);
    }

    [Theory]
    [InlineData("MaxAngle", "1*1.5", "can only be multiplied by a whole number")]
    [InlineData("Type", "1*2", "Type can't be multiplied")]
    [InlineData("CreaturesCanEat", "1*2", "can't be multiplied")]
    [InlineData("MaxScale", "big", "must be a number")]
    [InlineData("MaxScale", "  ", "Type the new value")]
    [InlineData("DrawDistance", "Objects", "can't be edited")]
    public void A_value_that_cant_be_used_is_refused_before_anything_changes(string attribute, string typed, string reason)
    {
        Assert.False(BulkChange.TryFromValueBox(Attribute(attribute), typed, NewProp(1, 1), out _, out string? error));
        Assert.Contains(reason, error);
    }

    [Fact]
    public void Model_and_placement_come_from_their_lists()
    {
        Biome biome = NewBiome();

        BulkChange.Model("TREE.SCENE.MBIN").ApplyTo([biome], [PropCategory.Landmarks]);
        BulkChange.Placement("FOREST").ApplyTo([biome], [PropCategory.DetailObjects]);

        Assert.All(biome.Landmarks, prop => Assert.Equal("TREE.SCENE.MBIN", prop.ModelPath));
        Assert.Equal("FOREST", biome.DetailObjects[0].Placement);
        Assert.Equal("ROCKCLUMP", biome.Landmarks[0].Placement);
    }
}
