using Plumgen.Core.Biomes;
using Plumgen.Core.Preview;

namespace Plumgen.Core.Validation;

public sealed partial class BiomeValidator
{
    // protect ground cover, interactive props and special scenery even on ordinary placements.
    private static readonly string[] ProtectedModels =
    [
        "GRASS", "/COMMON/FLOWERS/", "/GROUNDFLOWER", "/FOXGLOVE", "/FLORALPLANTSMALL",
        "/JUNGLE/DETAIL/TINYPLANTS", "/JUNGLE/SMALL/SMALLPLANT", "/RAINFOREST/SMALLPLANT/SMALLFLOWER01",
        "/DECORATIVESMALLFLOWERS", "/COMMON/PLANTS/SMALLFLOWERS", "/COMMON/INTERACTIVE", "/COMMON/COOKING/",
        "/COMMON/PLAYER/", "/RUINS/", "/BUILDINGS/", "/RARERESOURCE/", "/EFFECTS/", "/CREATURES/",
        "/BIOTANK", "/HYDROPOD", "/CRYSTALTINY", "/LIGHTNINGCLOUD", "/ISLANDMEDIUMBARE", "/ISLANDLARGEBARE",
        "/MSTRUCTURE", "/CONTOURTOWER",
    ];

    private HashSet<Prop> ApplyVlo(Biome biome)
    {
        var grown = new HashSet<Prop>(ReferenceEqualityComparer.Instance);
        var crowding = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        // both near lists can fill the same patch. count grass and other protected props too.
        foreach (Prop p in biome.Objects.Concat(biome.DetailObjects))
        {
            if (p.Coverage > 0 && _measurements.SizeOf(p.ModelPath) is { } size)
            {
                crowding[p.Placement] = crowding.GetValueOrDefault(p.Placement) + Footprint(p, size);
            }
        }

        foreach (PropCategory category in CategoryOrder)
        {
            var props = biome.PropsIn(category);
            bool near = category is PropCategory.Objects or PropCategory.DetailObjects;
            var candidates = new List<(int Index, double Factor)>();
            double flat = 0, slope = 0, flatLoss = 0, slopeLoss = 0;
            for (int i = 0; i < props.Count; i++)
            {
                Prop p = props[i];
                if (_measurements.SizeOf(p.ModelPath) is not { } size || !Active(p))
                {
                    continue;
                }
                double factor = Growth(p, category, size, crowding.GetValueOrDefault(p.Placement));
                if (!near)
                {
                    if (factor > 1)
                    {
                        Grow(props, i, factor, 1 / Math.Sqrt(factor), grown);
                    }
                    continue;
                }

                double weight = Math.Min(1, p.Coverage);
                flat += weight * p.FlatDensity;
                slope += weight * p.SlopeDensity;
                if (factor <= 1)
                {
                    continue;
                }

                candidates.Add((i, factor));
                double loss = weight * (1 - 1 / (factor * factor));
                flatLoss += loss * p.FlatDensity;
                slopeLoss += loss * p.SlopeDensity;
            }

            // keep at least three quarters of each near list's estimated spawns on both terrain types.
            double share = Math.Min(LossShare(flat, flatLoss), LossShare(slope, slopeLoss));
            foreach (var (index, factor) in candidates)
            {
                double density = 1 - share * (1 - 1 / (factor * factor));
                Grow(props, index, share < 1 ? 1 / Math.Sqrt(density) : factor, density, grown);
            }
        }
        return grown;
    }

    private static void Grow(List<Prop> props, int index, double scale, double density, HashSet<Prop> grown)
    {
        Prop p = props[index];
        var larger = p with
        {
            MinScale = p.MinScale * scale,
            MaxScale = p.MaxScale * scale,
            FlatDensity = p.FlatDensity * density,
            SlopeDensity = p.SlopeDensity * density,
        };
        if (larger.MaxScale > p.MaxScale)
        {
            props[index] = larger;
            grown.Add(larger);
        }
    }

    private static double LossShare(double total, double loss) => loss > total * 0.25 ? total * 0.25 / loss : 1;

    private static bool Active(Prop p) =>
        double.IsFinite(p.Coverage) && p.Coverage > 0 &&
        double.IsFinite(p.FlatDensity) && p.FlatDensity > 0 &&
        double.IsFinite(p.SlopeDensity) && p.SlopeDensity >= 0 &&
        p.MinScale > 0 && p.MaxScale >= p.MinScale && double.IsFinite(p.MaxScale) &&
        p.MinScaleY > 0 && p.MaxScaleY >= p.MinScaleY && double.IsFinite(p.MaxScaleY);

    private static double Footprint(Prop p, ModelSize size)
    {
        double width = size.Width * (p.MinScale + p.MaxScale) / 2;
        return width * width * Math.Max(p.FlatDensity, p.SlopeDensity);
    }

    private double Growth(Prop p, PropCategory category, ModelSize size, double crowding)
    {
        if (p.Type != PropType.Instanced || p.IsFloatingIsland || size.Lights != 0 || size.Emitters != 0 ||
            Math.Max(p.FlatDensity, p.SlopeDensity) >= 0.1 || p.Coverage > 1 ||
            PlacementOf(p) is not ("FLORACLUMP" or "FOREST" or "JAMESPATCH" or "ROCKCLUMP" or "BLANKETCLUMP" or
                "BARRENROCKCLUMP" or "SPARSECLUMP" or "SMALLCLUMP" or "LEVILARGEPATCH"))
        {
            return 1;
        }
        string path = PathOf(p);
        if (!path.StartsWith("MODELS/PLANETS/BIOMES/", StringComparison.Ordinal) || Has(path, ProtectedModels))
        {
            return 1;
        }

        double height = size.Height * p.MaxScale * p.MaxScaleY;
        double width = size.Width * p.MaxScale;
        if (!(height > 0 && width > 0 && size.Triangles > 0) || !double.IsFinite(height + width + size.Triangles))
        {
            return 1;
        }

        // cap the largest possible copy in metres. triangle density limits how far a simple mesh can stretch.
        double Limit(double maxHeight, double maxWidth, double trianglesPerSquareMetre) =>
            Math.Min(Math.Min(maxHeight / height, maxWidth / width),
                Math.Sqrt(size.Triangles / trianglesPerSquareMetre) / Math.Max(height, width));

        if (category is PropCategory.DistantObjects or PropCategory.Landmarks)
        {
            double limit = category == PropCategory.DistantObjects ? Limit(480, 400, 0.02) : Limit(160, 120, 0.5);
            // use the full multiplier until halfway to the limit, then taper smoothly.
            double half = (limit - 1) / 2;
            if (half <= 0)
            {
                return 1;
            }
            return _vloMultiplier - 1 <= half ? _vloMultiplier : limit - half * half / (_vloMultiplier - 1);
        }

        if (p.Coverage > 0.35 || Footprint(p, size) >= 0.25 || crowding > 0.75)
        {
            return 1;
        }
        double target = 1 + (_vloMultiplier - 1) * 2 / 9;
        return category switch
        {
            PropCategory.Objects when size.Triangles > 256 => Math.Min(target, Limit(height <= 1.7 ? 1.5 : 4, 4, 20)),
            PropCategory.DetailObjects when size.Triangles > 128 => Math.Min(target, Limit(1.2, 2.1, 50)),
            _ => 1,
        };
    }
}
