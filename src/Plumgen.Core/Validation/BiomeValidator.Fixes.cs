using Plumgen.Core.Biomes;

namespace Plumgen.Core.Validation;

// the fixes that don't depend on chance: crash fixes, 'fixes (recommended)' and 'fixes (optional)'
public sealed partial class BiomeValidator
{
    private const string MediumTree1 = "MODELS/PLANETS/BIOMES/COMMON/TREES/MEDIUMTREE1.SCENE.MBIN";
    private const string LargeTreeBare = "MODELS/PLANETS/BIOMES/HQFROZEN/FOLIAGE/LARGETREEBARE.SCENE.MBIN";
    private const string SmallFlowers = "MODELS/PLANETS/BIOMES/HQLUSHULTRA/DECORATIVESMALLFLOWERS.SCENE.MBIN";

    // tall props: kept upright
    private static readonly string[] TallProps =
    [
        "HUGETREE", "HQTREES", "HUGERING", "GAS", "ROCKY", "RUINS", "CACTUS", "FLAG", "HUGEPLATFORMROCK", "HUGEFUNGUS",
        "HUGESTRANDS", "HUGESWIRLPLANT", "RARELARGE", "VOLCANO", "SHARDINACTIVE", "DEADTREE", "MANGROVE", "DRACAENA",
        "LARGETREE", "HQFROZEN/TREES", "LUSHROOM", "LARGESHIELDTREE", "LARGESPIRE", "FUNGALTREE", "CONTOURTOWER",
        "LARGEMUSHROOM", "FLORALTREE", "FLYINGFERN", "FOXGLOVE", "ALIEN", "ALPINE", "MEDIUMTREE", "SKINNEDTREE",
        "RINGTREE", "HUGEROCKRING", "RAINFOREST", "TREELARGE", "WOODLAND", "LANDVERSIONS", "DEEPWATER", "NEVADA",
    ];

    // randomize the orientation of eligible props with no existing rotation.
    private static readonly string[] FacingTrees =
        ["HQTREES", "MEDIUMTREE1", "LARGETREE1", "DEADTREE", "HUGETREE", "HUGERINGTREE", "JUNGLE", "SUBZERO", "FROZEN", "WOODLAND", "SWAMP"];

    private static readonly string[] FacingProps =
    [
        "GAS", "ALIEN", "VOLCANO", "LARGESHARD", "ROCKY", "MANGROVELARGE", "GIANTWRECKEDSHIP", "CACTUS", "DRACAENA",
        "MOSSHUT", "ARRAYSHELLSAND", "ARRAYTWIST", "UMBRELLA", "SHROOM", "SHIELDTREE", "TENTACLE", "TOXIC", "BLENDROCK",
        "LARGEROCK", "BUBBLE", "HUGEOBJECT", "FLYINGFERN", "FOXGLOVE", "WALKER", "ALPINE", "BOULDER", "PLANTS",
        "RAINFOREST", "LANDVERSIONS", "UNDERWATER", "JUNGLE", "MEDIUMROCK", "FLOWERS", "GRASS", "FRAGMENT",
        "MEDIUMPLANT", "MOUNTAINROCK", "LAVAGEMS", "RADIOACTIVE", "LEAFDROPLET", "SMALL", "TINY", "HUGEPROP", "BUSH", "NEVADA",
    ];

    // real grass and small plants that may use the grass placement (others are thinned out). whole file names only
    private static readonly string[] GrassPlacementOk = new[]
    {
        "MEDIUMPLANT", "GROUNDFLOWER", "POOFBUSH", "YUKKA", "YUKKA02", "SCRUBGRASS", "SMALLCACTUS", "VOLUMEBUSH",
        "TALLGRASS", "CROSSGRASS", "BUTTERCUP", "SCABIOUS", "YARROW", "BARRENGRASSSMALL", "BUBBLELUSHGRASS",
        "GRASSBILLBOARD", "LONGALTGRASS", "NEWLUSHGRASS", "NEWPROCGRASS", "NEWSCRUBGRASS", "FERN", "FERNLIGHT",
        "COMMON/PLANTS/SMALLPLANT", "FRAGMENTS", "SMALLROCK", "GRAVELPATCHSANDBLEND", "FLORALPLANTSMALL02",
        "FROZEN/SMALLPROPS/SMALLPLANT", "CLOUDVERTCOLOUR", "GRAVELPATCHBLEND", "FROZENBUSHYGRASS",
        "FROZENGRASSLARGE", "SMALLSNOWCLUMPS", "DECORATIVEFERN", "DECORATIVESMALLFLOWERS", "TINYPLANTS",
        "SMALL/SMALLERODEPLANT", "SMALL/SMALLTENDRIL", "SMALLBLUESHROOMS", "SMALLSHROOMCLUSTER", "NOXIOUSGRASS",
        "TINYROCKS", "SMALLFLOWER01", "LEAFDROPLET", "BLOBFRAGMENTS", "SPORETUBESMALL", "TOXICGRASS",
        "SMALLPLANT01", "SMALLPLANT02", "CAVEGROUNDLEAVES", "DUDLEYA", "SMALLCAVEBUSH", "NEWCROSSGRASS",
        "SMALLCIELINGPLANT", "SMALLGLOWPLANT", "CAVE/SMALLPROP/SMALLPLANT", "SMALLROCKS", "SMALLSHRUB",
        "SPRIGBUSH", "SNOWFRAGMENTS", "FLUFFBUSH", "SCRUBBUSH", "TALLGRASSBILLBOARD",
        "COMMON/ROCKS/MEDIUM/MEDIUMROCK", "BLEND", "GRAVELPATCH", "GLOWGRASS",
    }.Select(word => word + ".SCENE.MBIN").ToArray();

    private static readonly string[] SmallPropWords = ["PLANT", "FOLIAGE", "ROCK", "GRASS", "FRAGMENT", "CLUMP", "PATCH", "SMALL", "STONE", "DETAIL", "TINY"];

    // grass that 'improved grass' makes shorter, wider and less dense
    private static readonly string[] ImprovableGrass = ["NEWCROSSGRASS", "NEWLUSHGRASS", "BUBBLELUSHGRASS"];

    // unrecognized placements produce no instances, including unused variants and typos in vanilla data.
    private static readonly Dictionary<string, string> InactivePlacementNames = new(StringComparer.Ordinal)
    {
        ["BARRENGRASSCLUX"] = "BARRENGRASSCLUM",
        ["BARRENROCKCLUMX"] = "BARRENROCKCLUMP",
        ["BLANKETCLUMPX"] = "BLANKETCLUMP",
        ["BLANKETCLUMX"] = "BLANKETCLUMP",
        ["CAVEROCKX"] = "CAVEROCKCLUMP",
        ["FLORACLUMPX"] = "FLORACLUMP",
        ["FLORACLUMX"] = "FLORACLUMP",
        ["FORESTX"] = "FOREST",
        ["FORESX"] = "FOREST",
        ["GRASSCLUMX"] = "GRASSCLUMP",
        ["GRASSX"] = "GRASS",
        ["JAMESPATCHX"] = "JAMESPATCH",
        ["JAMESPATCX"] = "JAMESPATCH",
        ["ROCKCLUMPX"] = "ROCKCLUMP",
        ["ROCKCLUMX"] = "ROCKCLUMP",
        ["SMALLCLUMPX"] = "SMALLCLUMP",
        ["SPARSECLUMPX"] = "SPARSECLUMP",
        ["SPARSECUMP"] = "SPARSECLUMP",
    };

    /// <summary>the placement names 'fix inactive placements' repairs, and their working names.</summary>
    public static IReadOnlyDictionary<string, string> InactivePlacements => InactivePlacementNames;

    // always on

    // detail objects and objects that the ship can't destroy, and crystaltiny props, crash the game
    private static Prop RequiredFixes(Prop p, Context c)
    {
        if (c.List is PropCategory.DetailObjects or PropCategory.Objects)
        {
            p = p with { DestroyedByPlayerShip = true };
        }
        if (PathOf(p).Contains("CRYSTALTINY", StringComparison.Ordinal))
        {
            p = p with { Coverage = 0, FlatDensity = 0 };
        }
        return p;
    }

    // recommended and optional

    private static Prop FixInactivePlacement(Prop p, Context c) =>
        InactivePlacementNames.TryGetValue(PlacementOf(p), out string? working) ? p with { Placement = working } : p;

    private Prop Underwater(Prop p, Context c)
    {
        double maxAngle = Setting("underwater.max_angle");
        if (IsSingle(p) && PathOf(p).Contains("UNDERWATER", StringComparison.Ordinal) && p.MaxAngle > maxAngle)
        {
            p = p with { MaxAngle = Put(maxAngle) };
            const double Limit = 0.002;
            if (p.FlatDensity > Limit)
            {
                p = p with { Coverage = Put(Limit * Power(Math.Min(p.FlatDensity / Limit, 3), 0.5) / 4) }; // square root: dense ones a bit less
            }
        }
        if (PathOf(p).Contains("CRYSTAL", StringComparison.Ordinal))
        {
            p = CapAngle(p, Setting("underwater.crystal_angle"));
        }
        return p;
    }

    private static Prop TreesInstanced(Prop p, Context c) =>
        Has(PathOf(p), "HQTREES", "MEDIUMTREE1", "LARGETREE1", "WOODLAND", "RAINFOREST", "ALPINE") ? p with { Type = PropType.Instanced } : p;

    private static Prop RandomFacing(Prop p, Context c)
    {
        string path = PathOf(p);
        bool facing = c.List == PropCategory.DetailObjects
            || (path.Contains("TREE", StringComparison.Ordinal) && Has(path, FacingTrees))
            || Has(path, FacingProps)
            || (path.Contains("CRYSTAL", StringComparison.Ordinal) && !path.Contains("LARGEPROP", StringComparison.Ordinal));
        return p.MaxYRotation == 0 && facing ? p with { MaxYRotation = 180 } : p;
    }

    private Prop Upright(Prop p, Context c)
    {
        if (!Has(PathOf(p), TallProps))
        {
            return p;
        }
        p = CapTilt(p, Setting("upright.max_tilt"));
        double height = Setting("upright.max_height");
        return CapScaleY(p, height, Math.Min(1.1, height), height);
    }

    // the default grass adjustment reduces the height-to-width ratio by a factor of four. skip grass already below
    // the vanilla minimum ratio of 0.33 so repeated validation does not flatten it further.
    private bool GrassAlreadyImproved(Prop p)
    {
        double shape = Setting("improved_grass.height") / Math.Max(Setting("improved_grass.width"), 0.01);
        return p.MaxScale > 0 && p.MaxScaleY / p.MaxScale <= Math.Max(0.5, 1.35 * shape);
    }

    // part of 'improved grass', before the grass is resized
    private Prop BubbleLushDensity(Prop p, Context c) =>
        c.List == PropCategory.DetailObjects && PlacementOf(p) == "GRASS" && PathOf(p).Contains("BUBBLELUSHGRASS", StringComparison.Ordinal)
            && !GrassAlreadyImproved(p)
            ? p with { FlatDensity = Put(p.FlatDensity * 1.4), Coverage = 1 }
            : p;

    private static Prop ThinGrassPlaced(Prop p, Context c)
    {
        if (PlacementOf(p) is not ("GRASS" or "GRASSCLUMP") || Has(PathOf(p), GrassPlacementOk))
        {
            return p;
        }
        foreach ((double above, double divisor) in new[] { (0.3, 5.0), (0.2, 4.0), (0.1, 2.0) })
        {
            if (p.FlatDensity > above)
            {
                return p with { FlatDensity = Put(p.FlatDensity / divisor) };
            }
        }
        return p;
    }

    private Prop ImprovedGrass(Prop p, Context c)
    {
        if (c.List != PropCategory.DetailObjects || PlacementOf(p) != "GRASS")
        {
            return p;
        }
        if (Has(PathOf(p), ImprovableGrass) && !GrassAlreadyImproved(p)) // shorter, wider, less dense (once)
        {
            double height = Setting("improved_grass.height"), width = Setting("improved_grass.width");
            p = p with
            {
                MinScaleY = Put(p.MinScaleY * height),
                MaxScaleY = Put(p.MaxScaleY * height),
                MinScale = Put(p.MinScale * width),
                MaxScale = Put(p.MaxScale * width),
                FlatDensity = Put(p.FlatDensity * Setting("improved_grass.density")),
            };
        }
        return p with { Coverage = 1 };
    }

    private Prop FixOversized(Prop p, Context c)
    {
        string path = PathOf(p);
        if (Has(path, "VOLCANO", "LARGESHARD", "MEDIUMVOLCANICROCKS"))
        {
            if (p.FlatDensity > Setting("fix_oversized.volcano_density"))
            {
                p = p with { FlatDensity = Put(p.FlatDensity / 2) };
            }
            p = p with { MinAngle = 0, MaxAngle = 10 };
        }
        if (path.Contains("SMALLTREE3", StringComparison.Ordinal)) // arched rainforest trees
        {
            p = p with { MaxAngle = 0 };
        }
        if (path.Contains("LARGEFIR01", StringComparison.Ordinal) && p.MaxScale > 1.4)
        {
            p = FlatScaleY(p with { MinScale = Put(p.MinScale / 2) });
        }
        if (Has(path, SmallPropWords))
        {
            if (c.List == PropCategory.DetailObjects && PlacementOf(p) != "GRASS") // else 'improved grass' would be undone
            {
                p = FlatScaleY(HalveScaleAbove(p, Setting("fix_oversized.detail_size")));
            }
            else if (c.List == PropCategory.Objects)
            {
                p = HalveScaleAbove(p, Setting("fix_oversized.object_size"));
            }
        }
        if (Has(path, "LIVINGSHIP/MEDIUM", "WEIRDPROP", "ROTATING", "GIANTCUBE", "SURFACEBLEND/MEDIUM", "GRAVELPATCH"))
        {
            p = FlatScaleY(HalveScaleAbove(p, 1.2));
        }
        return p;
    }

    // moved to detail objects by validate, which watches the prop's list
    private static Prop MoveFarGrass(Prop p, Context c) =>
        c.IsFar && Has(PathOf(p), "GRASS", "FLOWER", "DETAILBUBBLE", "GRAVELPATCH", "LEAFDROPLET")
            ? p with { TemplateCategory = PropCategory.DetailObjects }
            : p;

    private Prop CrashProne(Prop p, Context c)
    {
        string path = PathOf(p);
        if (path.Contains("WALKER.SCENE", StringComparison.Ordinal))
        {
            p = p with { Type = PropType.Single };
            double limit = Setting("crash_prone.walker_density");
            if (p.FlatDensity > limit)
            {
                p = p with { FlatDensity = Put(Rand(limit / 10, limit)) };
            }
        }
        if (path.Contains("LAVAGEMS", StringComparison.Ordinal))
        {
            p = p with { Type = PropType.Single };
            if (p.FlatDensity > Setting("crash_prone.lavagems_density"))
            {
                p = p with { FlatDensity = Put(p.FlatDensity / 2) };
            }
        }
        return p;
    }

    private Prop ReplaceBuggy(Prop p, Context c)
    {
        string path = PathOf(p);
        if ((c.List is PropCategory.DetailObjects or PropCategory.Objects) && path.Contains("LARGEOAK1", StringComparison.Ordinal))
        {
            return WithModel(p, SmallFlowers); // low-detail oak up close
        }
        if (c.List == PropCategory.DetailObjects && path.Contains("WOODLAND", StringComparison.Ordinal))
        {
            return WithModel(p, SmallFlowers); // low-detail woodland props up close
        }
        if (Has(path, "RAINFOREST/LARGEPLANT/SMALLTREE2", "RAINFOREST/LARGEPLANT/MEDIUMTREE2"))
        {
            return WithModel(p, LargeTreeBare); // 3-ring trees, bad collisions
        }
        if (path.Contains("FLORALTREE01", StringComparison.Ordinal))
        {
            return SwappedTreeTidy(WithModel(p, MediumTree1), 0.9, 1.0, 1.3); // disappears
        }
        if (path.Contains("STRAIGHTTREELARGE", StringComparison.Ordinal) && c.List != PropCategory.DistantObjects) // always-green leaves
        {
            return SwappedTreeTidy(WithModel(p, "MODELS/PLANETS/BIOMES/ALPINE/LARGEPLANT/MEDIUMDEADTREE01.SCENE.MBIN"), 0.9, 1.0, 1.3);
        }
        return p;
    }
}
