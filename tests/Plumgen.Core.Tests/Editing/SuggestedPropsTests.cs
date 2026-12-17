using Plumgen.Core.Biomes;
using Plumgen.Core.Common;
using Plumgen.Core.Editing;

namespace Plumgen.Core.Tests.Editing;

public class SuggestedPropsTests
{
    private static readonly BiomeTemplate Template = new("test.csv",
    [
        new Prop { ModelPath = "CACTUS", Placement = "FLORACLUMP", MaxScale = 2, TemplateCategory = PropCategory.Landmarks },
        new Prop { ModelPath = "CACTUS", Placement = "GRASSCLUMP", MaxScale = 3, TemplateCategory = PropCategory.Objects },
        new Prop { ModelPath = "ROCK", Placement = "ROCKCLUMP" },
    ]);

    [Fact]
    public void Refresh_gives_every_prop_the_templates_props_with_its_model()
    {
        var biome = new Biome("test");
        biome.Landmarks.Add(new Prop { ModelPath = "CACTUS", Placement = "FOREST" });
        biome.DetailObjects.Add(new Prop { ModelPath = "GRASS", Placement = "GRASS", Suggestions = new ValueList<Prop>([Template.Props[2]]) });

        int withSuggestions = SuggestedProps.Refresh([biome], Template);

        Assert.Equal(1, withSuggestions);
        Assert.Equal(["FLORACLUMP", "GRASSCLUMP"], biome.Landmarks[0].Suggestions.Select(p => p.Placement));
        Assert.Empty(biome.DetailObjects[0].Suggestions); // an old suggestion from another template is gone
        Assert.Equal("FOREST", biome.Landmarks[0].Placement);
    }

    [Fact]
    public void Using_a_suggestion_copies_all_its_settings_and_keeps_the_suggestions()
    {
        var prop = new Prop { ModelPath = "CACTUS", Placement = "FOREST", Suggestions = Template.PropsUsingModel("CACTUS") };

        Prop changed = SuggestedProps.Use(prop, prop.Suggestions[1]);

        Assert.Equal("GRASSCLUMP", changed.Placement);
        Assert.Equal(3, changed.MaxScale);
        Assert.Equal(PropCategory.Objects, changed.TemplateCategory);
        Assert.Equal(prop.Suggestions, changed.Suggestions);
        Assert.True(SuggestedProps.Matches(changed, prop.Suggestions[1]));
        Assert.False(SuggestedProps.Matches(changed, prop.Suggestions[0]));
        Assert.False(SuggestedProps.Matches(prop, prop.Suggestions[1]));
    }
}
