using Plumgen.Core.Biomes;
using Plumgen.Core.Common;
using Plumgen.Core.Generation;

namespace Plumgen.Core.Tests.Generation;

/// <summary>checks generator constraints. seeded regression tests cover compatibility with plumgen 1.</summary>
public class BiomeGeneratorTests
{
    private const string Rock = "MODELS/PLANETS/BIOMES/BARREN/ROCKS/LARGEROCK.SCENE.MBIN";
    private const string Bush = "MODELS/PLANETS/BIOMES/BARREN/PLANTS/BUSH.SCENE.MBIN";
    private const string Unknown = "MODELS/PLANETS/BIOMES/WOODLAND/LARGEPLANT/LARGEOAK1.SCENE.MBIN";

    private static readonly BiomeTemplate Template = new("test.csv",
    [
        new Prop { ModelPath = Rock, Placement = "ROCKCLUMP", Coverage = 0.3, FlatDensity = 0.02, TemplateCategory = PropCategory.Landmarks },
        new Prop { ModelPath = Bush, Placement = "FLORACLUMP", Coverage = 0.2, FlatDensity = 0.05, TemplateCategory = PropCategory.Landmarks },
    ]);

    private static Dictionary<PropCategory, List<GenerationSlot>> Slots(int landmarks) =>
        Enum.GetValues<PropCategory>().ToDictionary(c => c, c => c == PropCategory.Landmarks ? Enumerable.Repeat(new GenerationSlot(Match: false), landmarks).ToList() : []);

    [Fact]
    public void Props_the_template_doesnt_have_are_removed_and_the_next_one_still_gets_its_settings()
    {
        // removing a prop must not skip the next entry and leave it with placeholder settings.
        for (int seed = 0; seed < 50; seed++)
        {
            Biome biome = new BiomeGenerator(new PythonRandom(seed)).Generate("B", Slots(6), _ => [Rock, Unknown, Bush], Template);

            Assert.All(biome.Landmarks, prop => Assert.NotEqual(Unknown, prop.ModelPath));
            Assert.All(biome.Landmarks, prop => Assert.NotEqual("WORDSTONE", prop.Placement));
            Assert.All(biome.Landmarks, prop => Assert.Single(prop.Suggestions)); // the template has 1 prop per model
        }
    }

    [Fact]
    public void Props_exactly_alike_are_spaced_out()
    {
        Biome biome = new BiomeGenerator(new PythonRandom(7)).Generate("B", Slots(5), _ => [Rock], Template);

        Assert.Equal(5, biome.Landmarks.Count);
        Assert.True(biome.Landmarks.Skip(1).All(prop => prop.Coverage <= 0.3 && prop.FlatDensity <= 0.02));
        Assert.Contains(biome.Landmarks.Skip(1), prop => prop.Coverage < 0.3 || prop.FlatDensity < 0.02);
    }

    [Fact]
    public void Detail_objects_never_repeat_a_model_or_get_two_dense_grasses()
    {
        string cross = "MODELS/PLANETS/BIOMES/COMMON/GRASS/NEWCROSSGRASS.SCENE.MBIN";
        string lush = "MODELS/PLANETS/BIOMES/LUSH/GRASS/NEWLUSHGRASS.SCENE.MBIN";
        var template = new BiomeTemplate("t.csv", new[] { cross, lush, Bush }.Select(m => new Prop { ModelPath = m, Placement = "GRASS", TemplateCategory = PropCategory.DetailObjects }));
        var slots = Enum.GetValues<PropCategory>().ToDictionary(c => c, c => c == PropCategory.DetailObjects ? Enumerable.Repeat(new GenerationSlot(Match: false), 6).ToList() : []);

        Biome biome = new BiomeGenerator(new PythonRandom(3)).Generate("B", slots, _ => [cross, lush, Bush], template);

        Assert.Equal(biome.DetailObjects.Count, biome.DetailObjects.Select(p => p.ModelPath).Distinct().Count());
        Assert.True(biome.DetailObjects.Count(p => p.ModelPath != Bush) <= 1);
    }

    [Theory]
    [InlineData("MODELS/PLANETS/BIOMES/FROZEN/LARGEPROPS/LARGETREE.SCENE.MBIN", "frozen grass flower")]
    [InlineData("MODELS/PLANETS/BIOMES/COMMON/BUILDINGS/FLAG.SCENE.MBIN", "industrial rocks")]
    [InlineData("MODELS/PLANETS/BIOMES/COMMON/WRECKS/BUILDABLEPARTS/WRECK.SCENE.MBIN", "")] // 'and' before 'or', like python
    [InlineData("MODELS/PLANETS/BIOMES/HQLUSH/HQTREES/HQTREEREF.SCENE.MBIN", "hqlush grass rocks flower plants foliage lush")]
    public void Theme_words_come_from_the_model_path(string model, string words) =>
        Assert.Equal(words, string.Join(' ', ThemeWords.Of(model)));
}
