using System.Text.Json;
using Plumgen.Core.Biomes;
using Plumgen.Core.Preview;
using Plumgen.GameFiles.GameData;
using Plumgen.GameFiles.Presets;

namespace Plumgen.GameFiles.Tests.Preview;

/// <summary>
/// compares preview values and labels for each preset at its original density and at 30 times that density.
/// </summary>
public class PreviewTests
{
    private static readonly PreviewReference Reference = PreviewData.Reference;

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
        JsonDocument.Parse(File.ReadAllText(TestData.PathOf("Preview", "expected-preview.json"))).RootElement;

    private static Biome Load(JsonElement expected)
    {
        Biome biome = BiomePresetFile.Load(RepoFiles.PathOf("Content", "_Presets", expected.GetProperty("preset").GetString()!));
        double factor = expected.GetProperty("density_factor").GetDouble();
        foreach (PropCategory category in Enum.GetValues<PropCategory>())
        {
            List<Prop> props = biome.PropsIn(category);
            for (int i = 0; i < props.Count; i++)
            {
                props[i] = props[i] with { FlatDensity = props[i].FlatDensity * factor };
            }
        }
        return biome;
    }

    private static void Close(double expected, double actual) =>
        Assert.True(Math.Abs(expected - actual) <= 1e-9 * Math.Max(1, Math.Abs(expected)), $"expected {expected}, got {actual}");

    private static void Close(JsonElement expected, double? actual)
    {
        if (expected.ValueKind == JsonValueKind.Null)
        {
            Assert.Null(actual);
            return;
        }
        Assert.NotNull(actual);
        Close(expected.GetDouble(), actual.Value);
    }

    private static RatingLevel Level(string key) => key switch
    {
        "heavy" => RatingLevel.Heavy,
        "high" => RatingLevel.High,
        "warning" => RatingLevel.Warnings,
        "normal" => RatingLevel.Normal,
        "light" => RatingLevel.Light,
        _ => RatingLevel.VeryLight,
    };

    [Fact]
    public void The_built_in_data_is_read()
    {
        Assert.Equal(123, Reference.VanillaBiomes.Count);
        Assert.Equal(1.78, Reference.SizeOf("MODELS/COMMON/CHARACTERS/ASTRONAUT/ASTRONAUT01.SCENE.MBIN")?.Height);
        Assert.Null(Reference.SizeOf("CUSTOMMODELS/MINE/THING.SCENE.MBIN"));
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void Load_and_ratings_are_the_same_as_in_the_Python_app(int index)
    {
        JsonElement expected = Expected()[index];
        Biome biome = Load(expected);

        double load = BiomePerformance.Load(biome, Reference);
        Close(expected.GetProperty("load").GetDouble(), load);

        LoadComparison? comparison = BiomeRating.CompareLoad(load, Reference);
        JsonElement loadRating = expected.GetProperty("load_rating");
        Close(loadRating[0].GetDouble(), comparison!.Percentile);
        Close(loadRating[1], comparison.Ratio);
        Assert.Equal(loadRating[2].GetString(), comparison.Words);

        foreach ((string key, bool ignoreDetail) in new[] { ("rating", false), ("rating_ignoring_detail", true) })
        {
            JsonElement rating = expected.GetProperty(key);
            Rating actual = BiomeRating.Rate(biome, Reference, ignoreDetail);
            Assert.Equal((Level(rating[0].GetString()!), rating[1].GetInt32()), (actual.Level, actual.Warnings));
            Close(rating[2].GetDouble(), actual.LoadRatio);
        }
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void Heavy_props_heights_and_scale_gaps_are_the_same_as_in_the_Python_app(int index)
    {
        JsonElement expected = Expected()[index];
        Biome biome = Load(expected);

        // ignore ordering when rounding produces equal displayed densities.
        Assert.Equal(expected.GetProperty("heavy").EnumerateArray().Select(h => (h[0].GetString(), h[1].GetString())).Order(),
            BiomePerformance.HeavyProps(biome, Reference).Select(h => ((string?)h.Short, (string?)h.Full)).Order());

        IReadOnlyList<PropHeight> heights = BiomePerformance.PropHeights(biome, Reference);
        JsonElement expectedHeights = expected.GetProperty("heights");
        Assert.Equal(expectedHeights.GetArrayLength(), heights.Count);
        for (int i = 0; i < heights.Count; i++)
        {
            JsonElement h = expectedHeights[i];
            Assert.Equal((h[0].GetString(), h[1].GetInt32(), h[2].GetString(), h[5].GetBoolean()),
                (heights[i].Category.ToString(), heights[i].Index, heights[i].Name, heights[i].Known));
            Close(h[3].GetDouble(), heights[i].Low);
            Close(h[4].GetDouble(), heights[i].High);
        }

        ScaleGap? gap = BiomePerformance.ScaleGap(heights);
        JsonElement expectedGap = expected.GetProperty("scale_gap");
        if (expectedGap.ValueKind == JsonValueKind.Null)
        {
            Assert.Null(gap);
            return;
        }
        Assert.NotNull(gap);
        Close(expectedGap[0].GetDouble(), gap.Ratio);
        Close(expectedGap[1].GetDouble(), gap.Below);
        Close(expectedGap[2].GetDouble(), gap.Above);
        Assert.Equal((expectedGap[3].GetString(), expectedGap[4].GetString()), (gap.BelowName, gap.AboveName));
        (double? percentile, bool warn) = BiomeRating.CompareScaleGap(gap.Ratio, Reference);
        Close(expected.GetProperty("scale_gap_rating")[0], percentile);
        Assert.Equal(expected.GetProperty("scale_gap_rating")[1].GetBoolean(), warn);
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void The_vanilla_comparison_is_the_same_as_in_the_Python_app(int index)
    {
        JsonElement expected = Expected()[index];
        Biome biome = Load(expected);

        IReadOnlyDictionary<PropCategory, ListDensity> compared = VanillaComparison.Compare(biome, Reference);
        foreach (PropCategory category in Enum.GetValues<PropCategory>())
        {
            JsonElement info = expected.GetProperty("compare").GetProperty(category.ToString());
            ListDensity actual = compared[category];
            Close(info.GetProperty("amount").GetDouble(), actual.Amount);
            Assert.Equal(info.GetProperty("count").GetInt32(), actual.Count);
            Close(info.GetProperty("median").GetDouble(), actual.Median);
            Close(info.GetProperty("ratio"), actual.Ratio);
            Close(info.GetProperty("percentile"), actual.Percentile);
            Assert.Equal(expected.GetProperty("describe").GetProperty(category.ToString()).GetString(),
                VanillaComparison.Describe(category, actual, Reference));
        }
        Assert.Equal(expected.GetProperty("closest").EnumerateArray().Select(name => name.GetString()), VanillaComparison.Closest(biome, Reference));
    }
}
