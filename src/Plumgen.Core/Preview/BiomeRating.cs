using System.Globalization;
using Plumgen.Core.Biomes;

namespace Plumgen.Core.Preview;

/// <summary>performance levels in descending order of severity.</summary>
public enum RatingLevel
{
    Heavy,
    High,
    Warnings,
    Normal,
    Light,
    VeryLight,
}

/// <summary>warning count, rating and estimated rendering cost relative to a typical vanilla biome.</summary>
public sealed record Rating(RatingLevel Level, int Warnings, double LoadRatio)
{
    /// <summary>e.g. "normal: 0 warnings, 1.2× load".</summary>
    public string Describe() => string.Create(CultureInfo.InvariantCulture,
        $"{BiomeRating.NameOf(Level)}: {Warnings} warning{(Warnings != 1 ? "s" : "")}, {LoadRatio:F1}× load");
}

/// <summary>a biome's load compared with the vanilla biomes.</summary>
/// <param name="Percentile">share of vanilla biomes with a lower load (0-100).</param>
/// <param name="Ratio">times the load of a typical vanilla biome.</param>
/// <param name="Words">e.g. "medium".</param>
public sealed record LoadComparison(double Percentile, double? Ratio, string Words);

/// <summary>rates biomes without simulating a map so the editor can colour large biome lists.</summary>
public static class BiomeRating
{
    // load relative to a typical vanilla biome.
    public const double LoadWarning = 4;
    public const double LoadHigh = 6;
    public const double LoadHeavy = 8;

    public static string NameOf(RatingLevel level) => level switch
    {
        RatingLevel.Heavy => "Heavy",
        RatingLevel.High => "High",
        RatingLevel.Warnings => "Warnings",
        RatingLevel.Normal => "Normal",
        RatingLevel.Light => "Light",
        _ => "Very light",
    };

    /// <summary>
    /// use the more severe of the warning and load ratings. ignoring detail warnings affects the count
    /// only. the load estimate always includes detail objects.
    /// </summary>
    public static Rating Rate(Biome biome, PreviewReference reference, bool ignoreDetailWarnings = false)
    {
        int warnings = BiomePerformance.HeavyProps(biome, reference, withDetailObjects: !ignoreDetailWarnings).Count;
        double ratio = CompareLoad(BiomePerformance.Load(biome, reference), reference)?.Ratio ?? 0;
        RatingLevel level = (warnings, ratio) switch
        {
            _ when warnings >= 4 || ratio >= LoadHeavy => RatingLevel.Heavy,
            _ when warnings >= 3 || ratio >= LoadHigh => RatingLevel.High,
            _ when warnings >= 1 || ratio >= LoadWarning => RatingLevel.Warnings,
            _ when ratio >= 0.8 => RatingLevel.Normal,
            _ when ratio >= 0.5 => RatingLevel.Light,
            _ => RatingLevel.VeryLight,
        };
        return new Rating(level, warnings, ratio);
    }

    /// <summary><paramref name="load"/> compared with the vanilla biomes' loads, or null without vanilla data.</summary>
    public static LoadComparison? CompareLoad(double load, PreviewReference reference)
    {
        List<double> loads = reference.VanillaBiomes.Where(b => b.Load is not null).Select(b => b.Load!.Value).Order().ToList();
        if (loads.Count == 0)
        {
            return null;
        }
        double typical = loads[loads.Count / 2];
        double share = Percentile(load, loads);
        string words = load > loads[^1]
            ? string.Create(CultureInfo.InvariantCulture, $"heavier than ANY vanilla biome ({load / loads[^1]:F1}× the heaviest)")
            : share >= 90 ? "heavy (like the heaviest 10% of vanilla biomes)" : share >= 50 ? "medium" : "light";
        return new LoadComparison(share, typical != 0 ? load / typical : null, words);
    }

    /// <summary>
    /// compares the largest height gap with the vanilla distribution. warn above the 95th percentile or use a factor
    /// of six when reference data is unavailable.
    /// </summary>
    public static (double? Percentile, bool Warn) CompareScaleGap(double ratio, PreviewReference reference)
    {
        List<double> gaps = reference.VanillaBiomes.Where(b => b.ScaleGap is not null).Select(b => b.ScaleGap!.Value).Order().ToList();
        if (gaps.Count == 0)
        {
            return (null, ratio >= 6);
        }
        return (Percentile(ratio, gaps), ratio > gaps[Math.Min((int)(0.95 * gaps.Count), gaps.Count - 1)]);
    }

    /// <summary>share of <paramref name="values"/> below <paramref name="value"/> (equal ones count half), 0-100.</summary>
    public static double Percentile(double value, IReadOnlyCollection<double> values) =>
        100 * (values.Count(v => v < value) + 0.5 * values.Count(v => v == value)) / values.Count;
}
