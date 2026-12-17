using System.Globalization;
using System.Text.Json;
using Plumgen.Core.Biomes;
using Plumgen.Core.Common;
using Plumgen.Core.Editing;
using Plumgen.Core.GameData;
using Plumgen.Core.Generation;
using Plumgen.GameFiles.Templates;

namespace Plumgen.GameFiles.Tests.Generation;

/// <summary>replays seeded biome generation and individual prop additions against plumgen 1 fixtures.</summary>
public class GeneratorTests
{
    private static readonly Lazy<BiomeTemplate> Vanilla = new(() => BiomeTemplateFile.Load(RepoFiles.PathOf("Content", "_Biome Templates", "_Vanilla+Pre NMS.csv")));

    public static TheoryData<int> Cases()
    {
        var cases = new TheoryData<int>();
        for (int i = 0; i < Expected().GetArrayLength(); i++)
        {
            cases.Add(i);
        }
        return cases;
    }

    private static JsonElement Expected() =>
        JsonDocument.Parse(File.ReadAllText(TestData.PathOf("Generation", "expected-biomes.json"))).RootElement;

    [Theory]
    [MemberData(nameof(Cases))]
    public void The_same_seed_gives_the_same_biome_as_the_Python_app(int index)
    {
        JsonElement expected = Expected()[index];
        BiomeTemplate template = Vanilla.Value;
        Func<PropCategory, IReadOnlyList<string>> modelsFor = expected.GetProperty("from_template").GetBoolean() ? template.ModelsIn : StandardLists.ModelsFor;
        var generator = new BiomeGenerator(new PythonRandom(expected.GetProperty("seed").GetInt64()))
        {
            BlendMode = expected.GetProperty("blend").GetBoolean(),
        };

        Biome biome = generator.Generate("Biomes/Test/Biome 1",
            GenerationSettings.Copy(GenerationSettings.Preset(expected.GetProperty("preset").GetString()!).Slots), modelsFor, template);
        foreach (PropCategory category in Enum.GetValues<PropCategory>())
        {
            Assert.Equal(expected.GetProperty("generated").GetProperty(category.ToString()).GetInt32(), biome.PropsIn(category).Count);
        }

        generator.BlendMode = false;
        foreach (AddMode mode in new[] { AddMode.Match, AddMode.Random })
        {
            foreach (PropCategory category in Enum.GetValues<PropCategory>())
            {
                generator.AddProp(biome, category, mode, modelsFor(category), template);
            }
        }

        foreach (PropCategory category in Enum.GetValues<PropCategory>())
        {
            string[] props = expected.GetProperty("after_adds").GetProperty(category.ToString()).EnumerateArray().Select(p => p.GetString()!).ToArray();
            Assert.Equal(props.Length, biome.PropsIn(category).Count);
            for (int i = 0; i < props.Length; i++)
            {
                AssertSame(props[i], biome.PropsIn(category)[i], $"{category} {i}");
            }
        }
    }

    // parse the reference strings according to each field's type.
    private static void AssertSame(string python, Prop prop, string where)
    {
        string[] values = python.Split('|');
        string[] names = [.. PropAttribute.All.Take(25).Select(a => a.Name), "Suggestions"];
        object[] actual =
        [
            prop.Type, prop.ModelPath, prop.Placement, prop.MinHeight, prop.MaxHeight, prop.MinAngle, prop.MaxAngle,
            prop.MinScale, prop.MaxScale, prop.MinScaleY, prop.MaxScaleY, prop.PatchEdgeScaling, prop.MaxXZRotation,
            prop.MaxYRotation, prop.MaxRaise, prop.MaxLower, prop.DestroyedByPlayerShip, prop.DestroyedByTerrainEdit,
            prop.IsFloatingIsland, prop.CreaturesCanEat, prop.Coverage, prop.FlatDensity, prop.SlopeDensity,
            prop.SlopeMultiplier, prop.TemplateCategory, prop.Suggestions.Count,
        ];
        Assert.Equal(values.Length, actual.Length);
        for (int i = 0; i < values.Length; i++)
        {
            bool same = actual[i] switch
            {
                // match the editor's five-decimal precision.
                double number => number == PropNumbers.Round(double.Parse(values[i], CultureInfo.InvariantCulture)),
                bool flag => flag == bool.Parse(values[i]),
                int count => count == int.Parse(values[i], CultureInfo.InvariantCulture),
                _ => actual[i].ToString() == values[i],
            };
            Assert.True(same, $"{where} {names[i]}: Python {values[i]}, C# {actual[i]}");
        }
    }
}
