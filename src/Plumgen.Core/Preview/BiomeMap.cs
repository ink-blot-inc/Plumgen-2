using System.Collections.Concurrent;
using Plumgen.Core.Biomes;
using Plumgen.Core.GameData;

namespace Plumgen.Core.Preview;

/// <summary>position in metres from the map's top left, rendered size and source prop.</summary>
public sealed record MapDot(double X, double Y, double Diameter, double Height, PropCategory Category, string Model, int Index);

/// <summary>simulated patch of flat ground.</summary>
/// <param name="Extent">width in metres.</param>
/// <param name="Counts">full counts by category before sampling.</param>
/// <param name="Sample">fraction represented by <paramref name="Dots"/>. a value of one includes every prop.</param>
/// <param name="Notes">simulation limitations such as unknown placements.</param>
public sealed record MapResult(double Extent, IReadOnlyList<MapDot> Dots, IReadOnlyDictionary<PropCategory, int> Counts, double Sample, IReadOnlyList<string> Notes);

/// <summary>
/// simulates spawn patterns on flat ground. props with the same placement share a patch field across categories.
/// coverage sets the fraction of ground occupied by patches, and flat density sets the count per square metre within
/// them. total placements cover the whole map. the preview estimates spacing and size without reproducing terrain or
/// exact in-game positions.
/// </summary>
public static class BiomeMap
{
    /// <summary>at most this many dots are made per map (more: a fair sample; the counts stay true).</summary>
    public const int MaxDots = 9000;

    // region influence estimated from in-game observations.
    private const double RegionWeight = 1.5;

    private static readonly ConcurrentDictionary<(string Placement, double PatchSize, double Extent, double Resolution), PatchPattern> Patterns = new();

    /// <summary>
    /// samples the requested categories on a square of side <paramref name="extent"/> metres at intervals of
    /// <paramref name="resolution"/> metres. identical inputs produce the same map.
    /// </summary>
    public static MapResult Simulate(Biome biome, PreviewReference reference, double extent, IReadOnlyCollection<PropCategory> categories, double resolution)
    {
        var notes = new List<string>();
        var counts = categories.ToDictionary(category => category, _ => 0);
        var plans = new List<(PropCategory Category, int Index, Prop Prop, double Expected, IReadOnlyList<int>? Cells, PatchPattern? Pattern)>();
        foreach (PropCategory category in categories)
        {
            List<Prop> props = biome.PropsIn(category);
            for (int index = 0; index < props.Count; index++)
            {
                Prop prop = props[index];
                double density = Math.Max(prop.FlatDensity, 0);
                double coverage = Math.Clamp(prop.Coverage, 0, 1);
                PlacementSettings? placement = StandardLists.SettingsOf(prop.Placement.ToUpperInvariant());
                if (placement is null)
                {
                    notes.Add($"{BiomePerformance.ShortName(prop.ModelPath)}: placement {prop.Placement} isn't one the game knows: spawns nothing");
                    continue;
                }
                if (placement.CoverageType == "Total")
                {
                    // for unpatched placements, apply coverage uniformly across the map.
                    plans.Add((category, index, prop, density * coverage * extent * extent, null, null));
                    continue;
                }
                PatchPattern pattern = Patterns.GetOrAdd((placement.Name, placement.PatchSize, extent, resolution),
                    key => new PatchPattern(key.Placement, key.Extent, key.Resolution, key.PatchSize, RegionSize(placement)));
                IReadOnlyList<int> cells = pattern.Cells(coverage);
                plans.Add((category, index, prop, density * cells.Count * resolution * resolution, cells, pattern));
            }
        }

        // too many to draw: make a fair sample directly (not all of them, then thrown away: could be millions)
        double total = plans.Sum(plan => plan.Expected);
        double sample = total > 0 ? Math.Min(1.0, MaxDots / total) : 1.0;
        var dots = new List<MapDot>();
        foreach ((PropCategory category, int index, Prop prop, double expected, IReadOnlyList<int>? cells, PatchPattern? pattern) in plans)
        {
            var random = new Random(StableHash($"{biome.Name}|{category}|{index}|{prop.ModelPath}"));
            counts[category] += (int)Math.Round(expected);
            double drawn = expected * sample;
            int count = (int)drawn + (random.NextDouble() < drawn - (int)drawn ? 1 : 0);
            ModelSize? size = reference.SizeOf(prop.ModelPath);
            double width = size?.Width ?? BiomePerformance.DefaultSize(category);
            double height = size?.Height ?? width;
            double low = Math.Min(Math.Max(prop.MinScale, 0), Math.Max(prop.MaxScale, 0));
            double high = Math.Max(Math.Max(prop.MinScale, 0), Math.Max(prop.MaxScale, 0));
            string model = BiomePerformance.ShortName(prop.ModelPath);
            for (int n = 0; n < count; n++)
            {
                double x, y;
                if (cells is null || pattern is null)
                {
                    x = random.NextDouble() * extent;
                    y = random.NextDouble() * extent;
                }
                else if (cells.Count > 0)
                {
                    int cell = cells[random.Next(cells.Count)];
                    x = ((cell % pattern.Size) + random.NextDouble()) * resolution;
                    y = ((cell / pattern.Size) + random.NextDouble()) * resolution;
                }
                else
                {
                    break;
                }
                double scale = high > low ? low + ((high - low) * random.NextDouble()) : high;
                dots.Add(new MapDot(x, y, width * scale, height * scale, category, model, index));
            }
        }
        // short ones first: from above, tall props cover short ones
        return new MapResult(extent, dots.OrderBy(dot => dot.Height).ToList(), counts, sample, notes);
    }

    // region width in metres equals patch size times region scale. zero disables regional grouping.
    private static double RegionSize(PlacementSettings placement) =>
        placement.CoverageType == "SmoothPatch" && placement.RegionScale > 1 ? placement.PatchSize * placement.RegionScale : 0;

    // use fnv-1a to keep the map seed stable across processes. runtime string hashes vary between runs.
    internal static int StableHash(string text)
    {
        uint hash = 2166136261;
        foreach (char c in text)
        {
            hash = (hash ^ c) * 16777619;
        }
        return unchecked((int)hash);
    }

    /// <summary>
    /// combine noise at the patch scale and half that scale to vary patch edges. a regional layer groups patches when
    /// the placement specifies a region size.
    /// </summary>
    private sealed class PatchPattern
    {
        private readonly double[] _values;
        private readonly double[] _sorted;

        public PatchPattern(string name, double extent, double resolution, double patchSize, double region)
        {
            Size = Math.Max((int)(extent / resolution), 1);
            var random = new Random(StableHash(name));
            var layers = new List<(double Cell, double Weight, double[,] Lattice)>();
            var sizes = new List<(double, double)> { (patchSize, 1.0), (patchSize / 2, 0.45) };
            if (region > patchSize * 1.5)
            {
                sizes.Add((region, RegionWeight));
            }
            foreach ((double size, double weight) in sizes)
            {
                double cell = Math.Max(size, resolution * 1.5);
                int count = (int)(extent / cell) + 3;
                var lattice = new double[count, count];
                for (int j = 0; j < count; j++)
                {
                    for (int i = 0; i < count; i++)
                    {
                        lattice[j, i] = random.NextDouble();
                    }
                }
                layers.Add((cell, weight, lattice));
            }

            _values = new double[Size * Size];
            for (int j = 0; j < Size; j++)
            {
                for (int i = 0; i < Size; i++)
                {
                    double x = (i + 0.5) * resolution, y = (j + 0.5) * resolution;
                    double total = 0;
                    foreach ((double cell, double weight, double[,] lattice) in layers)
                    {
                        double gx = x / cell, gy = y / cell;
                        int x0 = (int)gx, y0 = (int)gy;
                        double fx = gx - x0, fy = gy - y0;
                        fx = fx * fx * (3 - (2 * fx)); // smooth: no grid lines
                        fy = fy * fy * (3 - (2 * fy));
                        double top = (lattice[y0, x0] * (1 - fx)) + (lattice[y0, x0 + 1] * fx);
                        double bottom = (lattice[y0 + 1, x0] * (1 - fx)) + (lattice[y0 + 1, x0 + 1] * fx);
                        total += weight * ((top * (1 - fy)) + (bottom * fy));
                    }
                    _values[(j * Size) + i] = total;
                }
            }
            _sorted = [.. _values.Order()];
        }

        /// <summary>grid cells across.</summary>
        public int Size { get; }

        /// <summary>the grid cells inside the patches: the highest <paramref name="coverage"/> share of the pattern.</summary>
        public IReadOnlyList<int> Cells(double coverage)
        {
            if (coverage >= 1)
            {
                return Enumerable.Range(0, _values.Length).ToList();
            }
            if (coverage <= 0)
            {
                return [];
            }
            double threshold = _sorted[Math.Min((int)((1 - coverage) * _sorted.Length), _sorted.Length - 1)];
            return Enumerable.Range(0, _values.Length).Where(index => _values[index] >= threshold).ToList();
        }
    }
}
