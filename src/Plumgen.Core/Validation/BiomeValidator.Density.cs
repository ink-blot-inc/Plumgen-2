using System.Text.RegularExpressions;
using Plumgen.Core.Biomes;

namespace Plumgen.Core.Validation;

// 'density', 'if the game crashes' (constrain) and 'risky' (single type): limits per placement
public sealed partial class BiomeValidator
{
    // all 'core' placements: core, coreb...coref, natcore..., suppcore..., optionally ending in 2 or 3
    [GeneratedRegex("^(NAT|SUPP)?CORE[B-F]?([23]?)$")]
    private static partial Regex CorePlacement();

    // coverage, density and scale limits for each placement.
    private static readonly Dictionary<PropCategory, Dictionary<string, (double Coverage, double Density, double Scale)>> SpecialLimits = new()
    {
        [PropCategory.Objects] = new(StringComparer.Ordinal)
        {
            ["FLORACLUMP"] = (0.4, 0.035, 2.0),
            ["BARRENROCKCLUMP"] = (0.24, 0.04, 2.0),
            ["FOREST"] = (0.425, 0.007, 4.0),
            ["BLANKETCLUMP"] = (0.2, 0.06, 2.0),
            ["JAMESPATCH"] = (0.3, 0.01, 2.0),
            ["SPARSECLUMP"] = (0.24, 0.01, 30.0),
            ["ROCKCLUMP"] = (0.3, 0.02, 2.0),
            ["CAVEROCKCLUMP"] = (2.0, 0.005, 1.1),
            ["CAVEGRASSCLUMP"] = (0.5, 0.03, 0.6),
            ["FORESTX"] = (0.325, 0.005, 1.2),
        },
        [PropCategory.Landmarks] = new(StringComparer.Ordinal)
        {
            ["FLORACLUMP"] = (0.5, 0.022, 30.0),
            ["JAMESPATCH"] = (0.3, 0.015, 20.0),
            ["BLANKETCLUMP"] = (0.21, 0.07, 6.0),
            ["BARRENROCKCLUMP"] = (0.25, 0.034, 6.0),
            ["FOREST"] = (0.4, 0.025, 30.0),
            ["SPARSECLUMP"] = (0.2, 0.055, 30.0),
            ["LEVILARGEPATCH"] = (0.18, 0.0042, 6.0),
        },
        [PropCategory.DistantObjects] = new(StringComparer.Ordinal)
        {
            ["BARRENROCKCLUMP"] = (0.24, 0.001, 30.0),
            ["FLORACLUMP"] = (0.3, 0.022, 30.0),
            ["SPARSECLUMP"] = (0.2, 0.055, 30.0),
            ["JAMESPATCH"] = (0.3, 0.005, 30.0),
            ["FOREST"] = (0.5, 0.005, 30.0),
            ["BLANKETCLUMP"] = (0.15, 0.005, 4.0),
        },
    };

    // these placements use different scale limits when increasing density.
    private static readonly Dictionary<string, double> ObjectsIncreaseScale = new(StringComparer.Ordinal)
    {
        ["FLORACLUMP"] = 4.0,
        ["BARRENROCKCLUMP"] = 4.0,
        ["BLANKETCLUMP"] = 4.0,
        ["JAMESPATCH"] = 4.0,
        ["ROCKCLUMP"] = 4.0,
    };

    // detail objects: (coverage limit, density above which single props get less coverage)
    private static readonly Dictionary<string, (double Coverage, double Density)> DetailLimits = new(StringComparer.Ordinal)
    {
        ["FLORACLUMP"] = (0.3, 0.1),
        ["BARRENROCKCLUMP"] = (0.42, 0.15),
        ["BLANKETCLUMP"] = (0.35, 0.1),
        ["JAMESPATCH"] = (0.5, 0.1),
        ["RESCORE"] = (6.0, 0.009),
        ["RESCORE2"] = (6.0, 0.009),
        ["RESCORE4"] = (6.0, 0.009),
        ["SMALLCLUMP"] = (0.3, 0.04),
        ["GENGRASS"] = (0.5, 0.15),
        ["ROCKCLUMP"] = (0.25, 0.1),
        ["SPARSECLUMP"] = (0.21, 0.04),
        ["GRASSCLUMP"] = (0.12, 0.15),
        ["SPARSECUMP"] = (0.2, 0.03),
        ["BARRENGRASSCLUM"] = (0.4, 0.04),
        ["RESCORE2X"] = (6.0, 0.008),
        ["GRASS"] = (1.0, 0.15),
        ["FLORACLUMPX"] = (0.15, 0.02),
        ["RESCORE4X"] = (6.0, 0.008),
        ["FOREST"] = (0.24, 0.012),
        ["BLANKETCLUMPX"] = (0.08, 0.0005),
        ["BARRENROCKCLUMX"] = (0.25, 0.01),
        ["BARRENGRASSCLUX"] = (0.2, 0.01),
        ["JAMESPATCHX"] = (0.4, 0.015),
    };

    // look up the limits for this category and placement. return null if no rule applies.
    private static (double Coverage, double Density, double Scale)? PlacementLimits(PropCategory list, string placement)
    {
        Match match = CorePlacement().Match(placement);
        if (!match.Success)
        {
            return SpecialLimits.TryGetValue(list, out var limits) && limits.TryGetValue(placement, out var found) ? found : null;
        }
        bool natural = match.Groups[1].Success; // natcore / suppcore: half the coverage
        string digit = match.Groups[2].Value;
        bool hasDigit = digit.Length > 0;
        if (list == PropCategory.Objects)
        {
            double density = digit == "2" ? 0.005 : 0.0055;
            double coverage = !hasDigit ? (natural ? 0.15 : 0.3) : (natural ? 0.12 : 0.24);
            return (coverage, density, hasDigit ? 2.0 : 4.0);
        }
        if (list is PropCategory.Landmarks or PropCategory.DistantObjects)
        {
            bool landmarks = list == PropCategory.Landmarks;
            double density = digit switch
            {
                "2" => landmarks ? 0.0078 : 0.0031,
                "3" => landmarks ? 0.009 : 0.0035,
                _ => landmarks ? 0.0042 : 0.0027,
            };
            double coverage = landmarks ? (natural ? 0.18 : 0.36) : (natural ? 0.11 : 0.22);
            return (coverage, density, hasDigit ? 30.0 : 50.0);
        }
        return null;
    }

    private Prop IncreaseDensity(Prop p, Context c)
    {
        if (c.List is not (PropCategory.Objects or PropCategory.Landmarks) || Has(PathOf(p), NotGrowable) || IsSingle(p))
        {
            return p;
        }
        string placement = PlacementOf(p);
        if (PlacementLimits(c.List, placement) is not { } limits)
        {
            return p;
        }
        // only props up to this size get denser
        double scaleLimit;
        if (c.List == PropCategory.Objects && placement == "CORE3")
        {
            scaleLimit = 2.0;
        }
        else if (c.List == PropCategory.Objects && CorePlacement().IsMatch(placement))
        {
            scaleLimit = 4.0 / 1.2;
        }
        else
        {
            scaleLimit = c.List == PropCategory.Objects ? ObjectsIncreaseScale.GetValueOrDefault(placement, limits.Scale) / 1.2 : limits.Scale / 1.2;
        }
        double target = limits.Density * 0.7;
        double density = p.FlatDensity;
        if (density < target && p.MaxScale <= scaleLimit && Chance(Setting("increase_density.share") / 100))
        {
            // e.g. half way to the usual density
            p = p with { FlatDensity = Put(density + ((target - density) * Setting("increase_density.step") / 100)) };
        }
        return p;
    }

    // one checkbox per list: validate only runs it for the ticked ones
    private Prop ConstrainProp(Prop p, Context c)
    {
        double coverage = p.Coverage, density = p.FlatDensity;
        if (c.List == PropCategory.DetailObjects)
        {
            if (!DetailLimits.TryGetValue(PlacementOf(p), out var detail))
            {
                return p;
            }
            if (coverage > 3 * detail.Coverage)
            {
                p = p with { Coverage = Put(3 * detail.Coverage) };
            }
            if (density > detail.Density && IsSingle(p))
            {
                p = p with { Coverage = Put(detail.Density * Power(Math.Min(density / detail.Density, 3), 0.5) / 4) }; // square root
            }
            return p;
        }
        if (PlacementLimits(c.List, PlacementOf(p)) is not { } limits)
        {
            return p;
        }
        if (coverage > 3 * limits.Coverage)
        {
            p = p with { Coverage = Put(3 * limits.Coverage) };
        }
        double densityLimit = limits.Density * 0.7;
        if (density > densityLimit)
        {
            // square root: by default at most 1.41x the limit
            double compressed = densityLimit * Power(Math.Min(density / densityLimit, Setting("constrain.density")), 0.5);
            p = p with { FlatDensity = Put(IsSingle(p) ? compressed / 2 : compressed) };
            double maxScale = p.MaxScale, scaleLimit = limits.Scale / 2;
            if (maxScale > scaleLimit)
            {
                double newScale = Math.Min(maxScale, Setting("constrain.size") * scaleLimit);
                p = p with { MaxScale = Put(newScale), MinScale = Put(newScale * 0.75) };
            }
        }
        return p;
    }

    private static Prop SingleType(Prop p, Context c) =>
        c.IsFar && Has(PathOf(p), "BUILDING", "CONSTRUCT", "PYRAMID", "MODULARPARTSTYPE", "WRECKS", "SENTINEL", "WALKER",
            "LARGESHARD", "SINGLE", "LAVAGEMS", "VOLCANO", "ROTATINGDETAIL", "FRACTALCUBE")
            ? p with { Type = PropType.Single }
            : p;
}
