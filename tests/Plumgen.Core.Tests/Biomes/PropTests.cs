using Plumgen.Core.Biomes;
using Plumgen.Core.Common;

namespace Plumgen.Core.Tests.Biomes;

public class PropTests
{
    private static readonly Prop Grass = new() { ModelPath = "MODELS/GRASS.SCENE.MBIN", Placement = "GRASS", MaxScale = 1.2 };

    [Fact]
    public void An_edit_makes_a_changed_copy_and_leaves_the_original_alone()
    {
        Prop bigger = Grass with { MaxScale = 2 };

        Assert.Equal(2, bigger.MaxScale);
        Assert.Equal(1.2, Grass.MaxScale);
    }

    [Fact]
    public void Props_with_the_same_values_are_equal_including_their_suggestions()
    {
        Prop first = Grass with { Suggestions = new ValueList<Prop>([Grass with { Placement = "FLORACLUMP" }]) };
        Prop second = Grass with { Suggestions = new ValueList<Prop>([Grass with { Placement = "FLORACLUMP" }]) };

        Assert.Equal(first, second);
        Assert.NotEqual(first, second with { Suggestions = ValueList<Prop>.Empty });
    }

    [Fact]
    public void A_new_prop_has_the_Python_apps_defaults()
    {
        Assert.Equal(PropType.Instanced, Grass.Type);
        Assert.Equal(180, Grass.MaxYRotation);
        Assert.True(Grass.DestroyedByPlayerShip);
        Assert.True(Grass.DestroyedByTerrainEdit);
        Assert.False(Grass.IsFloatingIsland);
        Assert.True(Grass.CreaturesCanEat);
        Assert.Empty(Grass.Suggestions);
    }
}
