using System.Globalization;
using Plumgen.Core.Biomes;
using Plumgen.Core.Common;

namespace Plumgen.Core.Preview;

/// <summary>density and prop count for one category relative to vanilla biomes.</summary>
/// <param name="Amount">sum of each prop's flat density multiplied by coverage.</param>
/// <param name="Count">how many props the list has.</param>
/// <param name="Median">the vanilla biomes' median amount.</param>
/// <param name="Ratio">amount / median (null if the median is 0).</param>
/// <param name="Percentile">share of vanilla biomes with less (0-100), null without vanilla data.</param>
public sealed record ListDensity(double Amount, int Count, double Median, double? Ratio, double? Percentile);

/// <summary>compares density by category and identifies the closest vanilla biomes.</summary>
public static class VanillaComparison
{
    public static string NameOf(PropCategory category) => category switch
    {
        PropCategory.DistantObjects => "Distant objects",
        PropCategory.Landmarks => "Landmarks",
        PropCategory.Objects => "Objects",
        _ => "Detail objects",
    };

    /// <summary>
    /// estimated instances per square metre, summed across the category using flat density times coverage.
    /// </summary>
    public static double Amount(IEnumerable<Prop> props) =>
        PythonText.Sum(props.Select(prop => Math.Max(prop.FlatDensity, 0) * Math.Max(prop.Coverage, 0)));

    /// <summary>each list compared with the vanilla biomes.</summary>
    public static IReadOnlyDictionary<PropCategory, ListDensity> Compare(Biome biome, PreviewReference reference)
    {
        var result = new Dictionary<PropCategory, ListDensity>();
        foreach (PropCategory category in Enum.GetValues<PropCategory>())
        {
            double amount = Amount(biome.PropsIn(category));
            List<double> values = VanillaAmounts(category, reference);
            double median = Median(values);
            result[category] = new ListDensity(amount, biome.PropsIn(category).Count, median, median != 0 ? amount / median : null,
                values.Count > 0 ? BiomeRating.Percentile(amount, values) : null);
        }
        return result;
    }

    /// <summary>
    /// the vanilla biomes most like this one (most similar amounts on a log scale: 2× denser is as far as 2× sparser).
    /// </summary>
    public static IReadOnlyList<string> Closest(Biome biome, PreviewReference reference, int count = 3)
    {
        var amounts = Enum.GetValues<PropCategory>().ToDictionary(category => category, category => Amount(biome.PropsIn(category)));
        double Distance(VanillaBiome vanilla) => amounts.Sum(pair =>
            Math.Pow(Math.Log10(pair.Value + 1e-4) - Math.Log10(vanilla.Amounts.GetValueOrDefault(pair.Key) + 1e-4), 2));
        return reference.VanillaBiomes.OrderBy(Distance).Take(count).Select(vanilla => vanilla.Name).ToList();
    }

    /// <summary>e.g. "1.5× a typical vanilla biome; denser than 72% of all vanilla biomes."</summary>
    public static string Describe(PropCategory category, ListDensity density, PreviewReference reference)
    {
        List<double> values = VanillaAmounts(category, reference);
        if (values.Count == 0)
        {
            return "No vanilla numbers found.";
        }
        List<double> withAny = values.Where(value => value > 0).Order().ToList();
        int shareWith = (int)Math.Round(100.0 * withAny.Count / values.Count);
        if (density.Amount <= 0)
        {
            return string.Create(CultureInfo.InvariantCulture, $"None ({100 - shareWith}% of vanilla biomes have none either).");
        }
        double typical = withAny.Count > 0 ? withAny[withAny.Count / 2] : 0;
        string text = typical != 0 ? $"{RatioText(density.Amount / typical)} a typical vanilla biome" : "More than any vanilla biome";
        if (shareWith < 90)
        {
            text += string.Create(CultureInfo.InvariantCulture, $" that has any ({shareWith}% do)");
        }
        return text + string.Create(CultureInfo.InvariantCulture, $"; denser than {Math.Round(density.Percentile ?? 0)}% of all vanilla biomes.");
    }

    /// <summary>the vanilla amounts of a list, smallest first.</summary>
    public static List<double> VanillaAmounts(PropCategory category, PreviewReference reference) =>
        reference.VanillaBiomes.Select(vanilla => vanilla.Amounts.GetValueOrDefault(category)).Order().ToList();

    private static string RatioText(double ratio) =>
        ratio is >= 0.9 and <= 1.1 ? "About as dense as"
        : ratio >= 1 ? ratio.ToString("F1", CultureInfo.InvariantCulture) + "×" : ratio.ToString("F2", CultureInfo.InvariantCulture) + "×";

    // median of the sorted values, averaging the middle pair for an even count.
    private static double Median(List<double> sorted) =>
        sorted.Count == 0 ? 0 : sorted.Count % 2 == 1 ? sorted[sorted.Count / 2] : (sorted[(sorted.Count / 2) - 1] + sorted[sorted.Count / 2]) / 2;
}
