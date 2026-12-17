using Plumgen.Core.Biomes;

namespace Plumgen.Core.Tests.Biomes;

public class BiomeTemplateTests
{
    [Fact]
    public void Suggestions_for_a_model_are_the_templates_props_with_that_model_in_file_order()
    {
        var template = new BiomeTemplate("test.csv",
        [
            new Prop { ModelPath = "CACTUS", Placement = "FLORACLUMP" },
            new Prop { ModelPath = "ROCK", Placement = "ROCKCLUMP" },
            new Prop { ModelPath = "CACTUS", Placement = "GRASSCLUMP" },
        ]);

        Assert.Equal(["FLORACLUMP", "GRASSCLUMP"], template.PropsUsingModel("CACTUS").Select(p => p.Placement));
        Assert.Empty(template.PropsUsingModel("NOT IN THE TEMPLATE"));
    }

    [Fact]
    public void Lists_its_models_per_list_once_each_and_its_placements_A_to_Z()
    {
        var template = new BiomeTemplate("test.csv",
        [
            new Prop { ModelPath = "TREE", Placement = "FOREST", TemplateCategory = PropCategory.Landmarks },
            new Prop { ModelPath = "GRASS", Placement = "GRASS", TemplateCategory = PropCategory.DetailObjects },
            new Prop { ModelPath = "BUSH", Placement = "FLORACLUMP", TemplateCategory = PropCategory.Landmarks },
            new Prop { ModelPath = "TREE", Placement = "FOREST", TemplateCategory = PropCategory.Landmarks },
            new Prop { ModelPath = "ROCK", Placement = "", TemplateCategory = PropCategory.Objects },
        ]);

        Assert.Equal(["TREE", "BUSH"], template.ModelsIn(PropCategory.Landmarks));
        Assert.Empty(template.ModelsIn(PropCategory.DistantObjects));
        Assert.Equal(["FLORACLUMP", "FOREST", "GRASS"], template.Placements());
    }
}
