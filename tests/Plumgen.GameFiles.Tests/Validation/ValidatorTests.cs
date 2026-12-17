using System.Text.Json;
using Plumgen.Core.Biomes;
using Plumgen.Core.Common;
using Plumgen.Core.GameData;
using Plumgen.Core.Validation;
using Plumgen.GameFiles.Presets;
using Plumgen.GameFiles.Templates;

namespace Plumgen.GameFiles.Tests.Validation;

/// <summary>
/// replays seeded validation on presets and template props. covers defaults, all options, custom thresholds and
/// mandatory fixes alone.
/// </summary>
public class ValidatorTests
{
    private static readonly Lazy<BiomeTemplate> Vanilla = new(() => BiomeTemplateFile.Load(RepoFiles.PathOf("Content", "_Biome Templates", "_Vanilla+Pre NMS.csv")));

    private static readonly Lazy<JsonElement> Expected = new(() =>
        JsonDocument.Parse(File.ReadAllText(TestData.PathOf("Validation", "expected-validation.json"))).RootElement);

    public static TheoryData<int> Cases()
    {
        var cases = new TheoryData<int>();
        for (int i = 0; i < Expected.Value.GetArrayLength(); i++)
        {
            cases.Add(i);
        }
        return cases;
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void The_same_seed_changes_the_same_props_as_the_Python_app(int index)
    {
        JsonElement expected = Expected.Value[index];
        var biomes = expected.GetProperty("biomes").EnumerateArray().Select(b => BiomeFrom(b.GetProperty("name").GetString()!, b.GetProperty("before"))).ToList();
        var settings = new ValidationSettings(expected.GetProperty("params").EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetDouble()));
        var ticked = expected.GetProperty("enabled").EnumerateArray().Select(key => key.GetString()!).ToHashSet();
        var validator = new BiomeValidator(new PythonRandom(expected.GetProperty("seed").GetInt64()), settings);

        ValidationReport report = validator.Validate(biomes, ticked, Vanilla.Value, StandardLists.ModelsFor);

        string setup = expected.GetProperty("setup").GetString()!;
        foreach ((JsonElement python, Biome biome) in expected.GetProperty("biomes").EnumerateArray().Zip(biomes))
        {
            foreach (PropCategory category in Enum.GetValues<PropCategory>())
            {
                string[] props = python.GetProperty("after").GetProperty(category.ToString()).EnumerateArray().Select(p => p.GetString()!).ToArray();
                List<Prop> actual = biome.PropsIn(category);
                Assert.True(props.Length == actual.Count, $"{setup}, {biome.Name}, {category}: {actual.Count} props, Python has {props.Length}");
                for (int i = 0; i < props.Length; i++)
                {
                    (Prop prop, int suggestions) = PropFrom(props[i]);
                    Assert.True(SameRounded(prop, actual[i]) && suggestions == actual[i].Suggestions.Count,
                        $"{setup}, {biome.Name}, {category} {i}:\n  Python: {props[i]}\n  C#:     {string.Join('|', PropValueList.ToValues(actual[i]))}|{actual[i].Suggestions.Count}");
                }
            }
        }
        var pythonCounts = expected.GetProperty("counts").EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetInt32());
        Assert.Equal(pythonCounts, report.Counts.ToDictionary(entry => entry.Key, entry => entry.Count));
    }

    // allow differences in the fifth decimal place because validation runs on rounded prop values.
    private static bool SameRounded(Prop python, Prop actual)
    {
        string[] expected = PropValueList.ToValues(python), values = PropValueList.ToValues(actual);
        return expected.Zip(values).All(pair =>
            pair.First == pair.Second ||
            (double.TryParse(pair.First, System.Globalization.CultureInfo.InvariantCulture, out double a) &&
             double.TryParse(pair.Second, System.Globalization.CultureInfo.InvariantCulture, out double b) &&
             Math.Abs(a - b) <= 2e-5 * Math.Max(1, Math.Abs(a))));
    }

    private static Biome BiomeFrom(string name, JsonElement lists)
    {
        var biome = new Biome(name);
        foreach (PropCategory category in Enum.GetValues<PropCategory>())
        {
            biome.PropsIn(category).AddRange(lists.GetProperty(category.ToString()).EnumerateArray().Select(p => PropFrom(p.GetString()!).Prop));
        }
        return biome;
    }

    // each reference row contains 25 preset fields followed by the suggestion count.
    private static (Prop Prop, int Suggestions) PropFrom(string text)
    {
        string[] values = text.Split('|');
        return (PropValueList.ToProp(values[..PropValueList.ValueCount], ValueList<Prop>.Empty), int.Parse(values[^1], System.Globalization.CultureInfo.InvariantCulture));
    }
}
