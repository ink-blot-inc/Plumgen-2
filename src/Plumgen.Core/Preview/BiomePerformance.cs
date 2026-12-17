using System.Globalization;
using Plumgen.Core.Biomes;
using Plumgen.Core.Common;
using Plumgen.Core.GameData;

namespace Plumgen.Core.Preview;

/// <summary>warns when a model's density exceeds its vanilla range.</summary>
/// <param name="Short">one line, e.g. "largerock: 12.0× vanilla's max density".</param>
/// <param name="Full">the full explanation.</param>
public sealed record HeavyProp(string Short, string Full);

/// <summary>height range in metres for a prop that can spawn.</summary>
/// <param name="Known">false when the model's size isn't known (its list's usual size is used).</param>
public sealed record PropHeight(PropCategory Category, int Index, string Name, double Low, double High, bool Known);

/// <summary>largest gap between adjacent prop height ranges.</summary>
/// <param name="Ratio">above / below.</param>
/// <param name="Below">the top of the smaller props (metres).</param>
/// <param name="Above">the bottom of the bigger ones.</param>
public sealed record ScaleGap(double Ratio, double Below, double Above, string BelowName, string AboveName);

/// <summary>
/// estimates rendering cost, flags unusually dense props and calculates height ranges for the preview.
/// </summary>
public static class BiomePerformance
{
    /// <summary>width (and height) in metres of a model whose size isn't known: typical for its list.</summary>
    public static double DefaultSize(PropCategory category) => category switch
    {
        PropCategory.DistantObjects => 8.0,
        PropCategory.Landmarks => 4.0,
        PropCategory.Objects => 1.5,
        _ => 0.5,
    };

    /// <summary>what a prop costs to draw even if it's simple (added to its triangles).</summary>
    public const double TriangleOverhead = 200;

    /// <summary>a prop is "heavy" when it's this many times denser than the game ever uses its model...</summary>
    public const double DenseWarning = 10;

    /// <summary>...or this many times, for models with lights or particle effects.</summary>
    public const double DenseWarningLights = 5;

    /// <summary>whether the game recognizes the placement. unknown placements produce no instances.</summary>
    public static bool Spawns(Prop prop) => StandardLists.SettingsOf(prop.Placement.ToUpperInvariant()) is not null;

    /// <summary>
    /// estimates nearby rendering cost from instances per square metre and the triangle count plus overhead per
    /// instance.
    /// </summary>
    public static double Load(Biome biome, PreviewReference reference)
    {
        double total = 0;
        foreach (Prop prop in biome.AllProps.Where(Spawns))
        {
            double triangles = reference.SizeOf(prop.ModelPath)?.Triangles ?? 1000;
            total += Math.Max(prop.FlatDensity, 0) * Math.Clamp(prop.Coverage, 0, 1) * (triangles + TriangleOverhead);
        }
        return total;
    }

    /// <summary>
    /// props much denser than the game ever uses their model, worst first (models with lights/particles first).
    /// detail objects are left out when <paramref name="withDetailObjects"/> is false.
    /// </summary>
    public static IReadOnlyList<HeavyProp> HeavyProps(Biome biome, PreviewReference reference, bool withDetailObjects = true)
    {
        var found = new List<(double Score, string Short, string Full)>();
        foreach (PropCategory category in Enum.GetValues<PropCategory>())
        {
            if (category == PropCategory.DetailObjects && !withDetailObjects)
            {
                continue;
            }
            foreach (Prop prop in biome.PropsIn(category))
            {
                string name = PreviewReference.ModelKey(prop.ModelPath).Split('/')[^1];
                double density = Math.Max(prop.FlatDensity, 0);
                if (reference.VanillaMaxDensity(prop.ModelPath) is not { } usual || usual <= 0 || density <= usual * DenseWarningLights)
                {
                    continue;
                }
                double times = density / usual;
                ModelSize? size = reference.SizeOf(prop.ModelPath);
                double lights = size?.Lights ?? 0;
                double emitters = size?.Emitters ?? 0;
                string usualText = PythonText.FormatG(usual);
                if (lights > 0 || emitters > 0)
                {
                    string extra = string.Join(", ", new[]
                    {
                        lights > 0 ? $"{PythonText.FormatG(lights)} light{(lights != 1 ? "s" : "")}" : "",
                        emitters > 0 ? $"{PythonText.FormatG(emitters)} particle emitter{(emitters != 1 ? "s" : "")}" : "",
                    }.Where(part => part.Length > 0));
                    found.Add((1000 + times, $"{name}: {F1(times)}× vanilla's max, {extra} each",
                        $"{name}: {F1(times)}× denser than the game ever uses it (vanilla's highest: {usualText}), and each one has {extra}. " +
                        "Heavy to draw: many of them can crash the game."));
                }
                else if (times >= DenseWarning)
                {
                    found.Add((times, $"{name}: {F1(times)}× vanilla's max density",
                        $"{name}: {F1(times)}× denser than the game ever uses it (vanilla's highest: {usualText})."));
                }
            }
        }
        // break ties by descending short and full descriptions to match the original tuple sort.
        return found.OrderByDescending(item => item.Score).ThenByDescending(item => item.Short, StringComparer.Ordinal)
            .ThenByDescending(item => item.Full, StringComparer.Ordinal).Select(item => new HeavyProp(item.Short, item.Full)).ToList();
    }

    /// <summary>
    /// computes height bounds from model height and both scale factors. excludes inactive props and unknown
    /// placements.
    /// </summary>
    public static IReadOnlyList<PropHeight> PropHeights(Biome biome, PreviewReference reference)
    {
        var heights = new List<PropHeight>();
        foreach (PropCategory category in Enum.GetValues<PropCategory>())
        {
            List<Prop> props = biome.PropsIn(category);
            for (int index = 0; index < props.Count; index++)
            {
                Prop prop = props[index];
                if (prop.FlatDensity <= 0 || prop.Coverage <= 0 || !Spawns(prop))
                {
                    continue;
                }
                ModelSize? size = reference.SizeOf(prop.ModelPath);
                double height = size?.Height ?? DefaultSize(category);
                double atMin = height * Math.Max(prop.MinScale, 0) * Math.Max(prop.MinScaleY, 0);
                double atMax = height * Math.Max(prop.MaxScale, 0) * Math.Max(prop.MaxScaleY, 0);
                heights.Add(new PropHeight(category, index, ShortName(prop.ModelPath), Math.Min(atMin, atMax), Math.Max(atMin, atMax), size is not null));
            }
        }
        return heights;
    }

    /// <summary>largest gap between prop height ranges, or null if there is no gap.</summary>
    public static ScaleGap? ScaleGap(IReadOnlyList<PropHeight> heights)
    {
        var ranges = heights.Select(h => (Low: Math.Max(h.Low, 0.05), High: Math.Max(h.High, 0.05), h.Name))
            .OrderBy(r => r.Low).ThenBy(r => r.High).ThenBy(r => r.Name, StringComparer.Ordinal).ToList();
        if (ranges.Count < 2)
        {
            return null;
        }
        ScaleGap? best = null;
        double reach = ranges[0].High;
        string reachName = ranges[0].Name;
        foreach ((double low, double high, string name) in ranges.Skip(1))
        {
            if (low > reach && (best is null || low / reach > best.Ratio))
            {
                best = new ScaleGap(low / reach, reach, low, reachName, name);
            }
            if (high > reach)
            {
                reach = high;
                reachName = name;
            }
        }
        return best;
    }

    /// <summary>extracts the model name without its directory and scene extension.</summary>
    public static string ShortName(string modelPath) => modelPath.Replace('\\', '/').Split('/')[^1].Split('.')[0];

    private static string F1(double value) => value.ToString("F1", CultureInfo.InvariantCulture);
}
