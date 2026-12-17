using Plumgen.Core.Biomes;

namespace Plumgen.Core.Validation;

// draw random values only when needed. changing the order shifts every subsequent seeded choice.
public sealed partial class BiomeValidator
{
    private const string HqTree = "MODELS/PLANETS/BIOMES/HQLUSH/HQTREES/HQTREEREF.SCENE.MBIN";
    private const string LargeOak = "MODELS/PLANETS/BIOMES/WOODLAND/LARGEPLANT/LARGEOAK1.SCENE.MBIN";
    private const string BurntHugeTree = "MODELS/PLANETS/BIOMES/BURNT/BURNTREMIX/HUGETREE.SCENE.MBIN";
    private const string JungleLargeTree = "MODELS/PLANETS/BIOMES/JUNGLE/LARGE/LARGETREE.SCENE.MBIN";
    private const string DesolateLargeTree = "MODELS/PLANETS/BIOMES/DESOLATE/LARGE/LARGETREE.SCENE.MBIN";
    private const string PrismTree = "CUSTOMMODELS/TREES_PRISM/MODELS/PLANETS/BIOMES/HQLUSH/HQTREES/HQTREEREF.SCENE.MBIN";
    private const string NoLeavesTree = "CUSTOMMODELS/TREES_NOLEAVES/MODELS/PLANETS/BIOMES/HQLUSH/HQTREES/HQTREEREF.SCENE.MBIN";
    private const string HugeRockRing = "MODELS/PLANETS/BIOMES/HUGEPROPS/HUGERING/HUGEROCKRING.SCENE.MBIN";
    private const string NewCrossGrass = "MODELS/PLANETS/BIOMES/COMMON/GRASS/NEWCROSSGRASS.SCENE.MBIN";

    // "small tree" checks
    private static readonly string[] TreeWords = ["HQTREE", "MEDIUMTREE", "LARGETREE", "ALPINE", "WOODLAND"];

    // props that are allowed to be big or are special: no giant trees, no density increase
    private static readonly string[] NotGrowable =
    [
        "LARGEFIR01", "ISLAND", "BUILDING", "CONSTRUCT", "PYRAMID", "WRECKS", "SENTINEL", "WALKER", "LARGESHARD",
        "MODULARPARTSTYPE", "LAVAGEMS", "VOLCANO", "ROTATINGDETAIL", "ROCKRING", "HUGE", "GIANT", "BIG", "UMBRELLA",
        "RAINFOREST", "LIVINGSHIP", "GRASS", "FLOWER", "DETAILBUBBLE", "GRAVELPATCH", "LEAFDROPLET", "BENDYTREE",
        "LARGETENTACLE", "MEDIUMPROP01", "FLORALTREE01", "STRAIGHTTREELARGE", "WEIRDPROP", "ROTATING", "MOUTHROCK", "PAGODA",
    ];

    // far-away arches become one of these (each tried in turn)
    private static readonly (double, string)[] ArchSwaps =
    [
        (0.2, HugeRockRing), (0.15, LargeTreeBare), (0.15, "MODELS/PLANETS/BIOMES/BARREN/HQ/LARGEHIVE.SCENE.MBIN"),
        (0.15, "MODELS/PLANETS/BIOMES/SWAMP/LARGEPLANT/MANGROVELARGE.SCENE.MBIN"),
        (0.15, "MODELS/PLANETS/BIOMES/SWAMP/LARGEPLANT/MANGROVELARGEFULL.SCENE.MBIN"),
        (0.2, "MODELS/PLANETS/BIOMES/WEIRD/HOUDINIPROPS/VORONOITREE.SCENE.MBIN"),
    ];

    private static readonly (double, string)[] SwampArchSwaps =
    [
        (0.1, HugeRockRing), (0.30, "MODELS/PLANETS/BIOMES/SWAMP/LARGEPLANT/MANGROVELARGE.SCENE.MBIN"),
        (0.60, "MODELS/PLANETS/BIOMES/SWAMP/LARGEPLANT/MANGROVELARGEFULL.SCENE.MBIN"),
    ];

    private Prop HugeProps(Prop p, Context c)
    {
        string path = PathOf(p);
        if (c.IsFar && PlacementOf(p) == "FLORACLUMP")
        {
            double maxScale = p.MaxScale, density = p.FlatDensity;
            // (sizes, tree density, density limit, new tree density, rock sizes, other density) for big and huge props
            ((double, double) Min, (double, double) Max, double TreeDensity, double DensityLimit, (double, double) NewDensity,
                (double, double) RockMin, (double, double) RockMax, (double, double) OtherDensity)? sizes = maxScale switch
                {
                    >= 19 and <= 25 => ((1.5, 2), (2.5, 3), 0.014, 0.007, (0.007, 0.014), (2, 3), (3, 4), (0.0035, 0.007)),
                    > 25 => ((2, 3), (3, 4), 0.007, 0.0035, (0.0035, 0.007), (3, 4), (4, 5), (0.0015, 0.0035)),
                    _ => null,
                };
            if (sizes is { } s)
            {
                if (Has(path, "RARELARGE", "GROUNDCRYSTALLARGE", "LARGESHARD", "LARGETENTACLE", "VOLCANO"))
                {
                    p = SetScale(p, s.Min, s.Max);
                }
                else if (Has(path, "RAINFOREST", "RUINS", "LARGEROCK")
                         || (path.Contains("LARGETREE", StringComparison.Ordinal) && !Has(path, "IRRADIATED", "NOXIOUS", "SUBZERO"))
                         || (path.Contains("LIVINGSHIP", StringComparison.Ordinal) && !path.Contains("ARRAY", StringComparison.Ordinal)))
                {
                    p = SetScale(p, s.RockMin, s.RockMax);
                }
                else if (path.Contains("TREE", StringComparison.Ordinal) && density > s.TreeDensity
                         && Has(path, "HQTREES", "ALPINE", "COMMON/TREES/MEDIUMTREE1", "COMMON/TREES/LARGETREE1", "FROZEN", "RAINFOREST",
                             "JUNGLE", "DEAD", "WOODLAND"))
                {
                    p = p with { FlatDensity = Put(Rand(s.NewDensity.Item1, s.NewDensity.Item2)) };
                }
                else if (density > s.DensityLimit)
                {
                    p = p with { FlatDensity = Put(Rand(s.OtherDensity.Item1, s.OtherDensity.Item2)) };
                }
            }
        }
        if (c.List == PropCategory.DistantObjects && Has(path, "LARGESHARD", "GIANTCUBE"))
        {
            p = SetScale(p, (2, 3), (3, 4.5));
        }
        return p;
    }

    private Prop Leaning(Prop p, Context c)
    {
        string path = PathOf(p);
        if (path.Contains("MOUTHROCK", StringComparison.Ordinal))
        {
            p = p with { FlatDensity = Put(p.FlatDensity / 2) };
            if (Odds("leaning.mouth_rock"))
            {
                p = p with { MaxYRotation = 5 };
            }
        }
        if (Has(path, "RUINS", "VORONOITREE", "GIANTCUBE", "WEIRDPROP") && Odds("leaning.other"))
        {
            p = p with { MaxYRotation = 5 };
        }
        return p;
    }

    private Prop JungleGrass(Prop p, string model, (double Low, double High) density)
    {
        p = p with { ModelPath = model, Placement = "JUNGLEGRASS", Coverage = 0.6 };
        p = p with { FlatDensity = Put(Rand(density.Low, density.High)), SlopeDensity = 0.1 };
        p = SetScaleY(p, (0.9, 1), (1, 1.1));
        return SetScale(p, (0.6, 0.8), (1.0, 1.2));
    }

    private Prop GrassVariety(Prop p, Context c)
    {
        if (!Odds("grass_variety.detail"))
        {
            return p;
        }
        string path = PathOf(p);
        if (c.List != PropCategory.DetailObjects)
        {
            return p;
        }
        if (Has(path, "GRASS/CROSSGRASS", "NEWCROSSGRASS", "DEEPGLOWGRASS", "NOXIOUSGRASS", "TOXICGRASS", "SCRUBGRASS"))
        {
            p = p with { Type = PropType.Instanced };
            if (Chance(0.33)) // wider, shorter new cross grass
            {
                p = p with { ModelPath = NewCrossGrass, MinScaleY = Put(p.MinScaleY / 2), MaxScaleY = Put(p.MaxScaleY / 2) };
                p = SetScale(p, (1.75, 2.0), (2.0, 2.5));
                return p with { FlatDensity = Put(p.FlatDensity / Rand(2, 3)), Coverage = 1 };
            }
            // jungle grass, one of 5 models
            string model = FirstChance(
                (0.15, "MODELS/PLANETS/BIOMES/UNDERWATER/DEEPWATER/SMALL/DEEPGLOWGRASS.SCENE.MBIN"),
                (0.15, NewCrossGrass),
                (0.15, "MODELS/PLANETS/BIOMES/NOXIOUS/DETAIL/NOXIOUSGRASS.SCENE.MBIN"),
                (0.15, "MODELS/PLANETS/BIOMES/TOXIC/SMALL/TOXICGRASS.SCENE.MBIN"))
                ?? "MODELS/PLANETS/BIOMES/BARREN/PLANTS/SCRUBGRASS.SCENE.MBIN";
            return JungleGrass(p, model, model == NewCrossGrass ? (0.9, 1.2) : (0.85, 1.15));
        }
        if (PlacementOf(p) == "GRASS" && path.Contains("BUBBLELUSHGRASS", StringComparison.Ordinal) && Chance(0.15))
        {
            p = p with { Placement = "JUNGLEGRASS", Coverage = 0.6 };
            return p with { FlatDensity = Put(Rand(0.9, 1.2)), SlopeDensity = 0.1, Type = PropType.Instanced };
        }
        if (path.Contains("SMALLROCK", StringComparison.Ordinal))
        {
            return p.FlatDensity > 1.4 ? SetScale(p, (0.8, 1), (1.3, 1.5)) : SetScale(p, (0.7, 0.9), (1.1, 1.4));
        }
        return p;
    }

    // part of 'swap some grass', after 'improved grass' made bubble lush grass denser
    private Prop CrossGrassToNew(Prop p, Context c)
    {
        if (PlacementOf(p) != "GRASS" || !PathOf(p).Contains("CROSSGRASS", StringComparison.Ordinal) || !Odds("grass_variety.cross"))
        {
            return p;
        }
        p = p with { ModelPath = NewCrossGrass, MinScaleY = Put(p.MinScaleY / 2), MaxScaleY = Put(p.MaxScaleY / 2) };
        p = SetScale(p, (2.25, 2.5), (2.5, 3.25));
        return p with { FlatDensity = Put(p.FlatDensity / 2), Coverage = 1 };
    }

    private Prop RuinsVariety(Prop p, Context c)
    {
        if (c.List is not (PropCategory.Landmarks or PropCategory.Objects) || !PathOf(p).Contains("RUINS", StringComparison.Ordinal))
        {
            return p;
        }
        p = p with { FlatDensity = Put(p.FlatDensity / 2) };
        if (p.FlatDensity < 0.04
            && FirstChance((Setting("ruins_variety.tree") / 100, DesolateLargeTree),
                (Setting("ruins_variety.rare") / 100, "MODELS/PLANETS/BIOMES/DESOLATE/RARE/RARELARGE.SCENE.MBIN")) is { } model)
        {
            p = WithModel(p, model);
        }
        return p;
    }

    private Prop DistantBuildings(Prop p, Context c)
    {
        if (c.List != PropCategory.DistantObjects || !Has(PathOf(p), "BUILDING", "CONSTRUCT", "PYRAMID", "MODULARPARTSTYPE", "WRECKS",
                "WALKER", "LARGESHARD", "VOLCANO", "GIANTCUBE", "HUGEROCKRING"))
        {
            return p;
        }
        p = FlatScaleY(p with { FlatDensity = Put(Rand(0.0006, 0.001)) });
        p = p with { Placement = "FLORACLUMP", Coverage = 0.18, SlopeDensity = 0.001 };
        return p.MaxAngle < 10 ? p with { MinAngle = 0, MaxAngle = 10 } : p;
    }

    // replace models before size limits are applied to the new props.
    private Prop TreeVarietyEarly(Prop p, Context c)
    {
        string path = PathOf(p);
        if (path.Contains("TREES_NOLEAVES", StringComparison.Ordinal) && !c.Biome.Contains("DEAD", StringComparison.Ordinal))
        {
            if (Odds("tree_variety.leafless_burnt"))
            {
                p = WithModel(p, BurntHugeTree);
            }
            else if (Odds("tree_variety.leafless_other"))
            {
                p = WithModel(p, Chance(0.7) ? JungleLargeTree : LargeOak);
            }
        }
        else if (path.Contains("HQTREE", StringComparison.Ordinal) && PlacementOf(p) == "FLORACLUMP")
        {
            double maxScale = p.MaxScale;
            if (maxScale > 5 && maxScale < 20)
            {
                if (Odds("tree_variety.hq_mix"))
                {
                    p = WithModel(p, Chance(0.5) ? BurntHugeTree : JungleLargeTree);
                }
                else if (Odds("tree_variety.hq_oak"))
                {
                    p = WithModel(p, LargeOak);
                }
            }
            else if (maxScale > 19 && Odds("tree_variety.large_hq_oak"))
            {
                p = WithModel(p, LargeOak);
            }
        }
        path = PathOf(p);
        if (path.Contains("MEDIUMTREE1", StringComparison.Ordinal) && p.FlatDensity < 0.05 && Odds("tree_variety.medium_jungle"))
        {
            p = WithModel(p, JungleLargeTree);
        }
        if (Has(path, "CACTUS", "DRACAENA", "RAINFOREST"))
        {
            p = CapTilt(p, 0);
            if (p.FlatDensity < 0.07 && Odds("tree_variety.desolate"))
            {
                p = WithModel(p, DesolateLargeTree);
            }
        }
        return p;
    }

    private Prop BiggerSmallTreesEarly(Prop p, Context c)
    {
        string path = PathOf(p);
        if ((p.MinScale < 0.9 || p.MaxScale < 1) && Has(path, TreeWords) && !path.Contains("LARGEFIR01", StringComparison.Ordinal))
        {
            double factor = SizeFactor("bigger_small_trees", 3.0);
            p = Chance(0.75) ? SetScale(p, (1.0, 1.2), (1.2, 1.4), factor) : SetScale(p, (1.2, 1.4), (1.4, 1.8), factor);
        }
        return p;
    }

    // a giant: upright, normal height, not on steep slopes (no floating giants)
    private Prop GiantTreeTidy(Prop p) => CapAngle(CapScaleY(CapTilt(p, 5), 1.1, (0.9, 1.0), (1.0, 1.1)), 20);

    private Prop GiantTreesEarly(Prop p, Context c)
    {
        if (!c.IsFar || PlacementOf(p) != "FLORACLUMP" || p.FlatDensity >= 0.08 || Has(PathOf(p), NotGrowable))
        {
            return p;
        }
        foreach ((string key, (double, double) min, (double, double) max) in new[]
                 { ("giant_trees.small", (15.0, 20.0), (20.0, 25.0)), ("giant_trees.medium", (20.0, 25.0), (25.0, 30.0)), ("giant_trees.large", (25.0, 30.0), (30.0, 35.0)) })
        {
            if (Odds(key))
            {
                p = GiantTreeTidy(SetScale(p, min, max, SizeFactor("giant_trees", 35.0)));
            }
        }
        return p;
    }

    private Prop ShrinkOversized(Prop p, Context c)
    {
        string path = PathOf(p);
        if (Has(path, "LIVINGSHIP/LARGE", "HUGEOBJECT", "SENTINEL", "BENDYTREE"))
        {
            if (p.MaxScale > 1.1)
            {
                p = p with { MinScale = 0.9, MaxScale = 1.1 };
            }
            p = FlatScaleY(p);
            if (p.FlatDensity > 0.02)
            {
                p = p with { FlatDensity = Put(Rand(0.0012, 0.0022)) };
            }
            p = p with { MaxXZRotation = 0 };
        }
        if (Has(path, "LARGETENTACLE", "RAINFOREST/LARGEPLANT/LARGETREE1"))
        {
            p = CapAngle(FlatScaleY(HalveScaleAbove(p, 1.3)) with { MaxXZRotation = 0 }, 20);
            if (p.FlatDensity > 0.002)
            {
                p = p with { FlatDensity = Put(Rand(0.0012, 0.0022)) };
            }
        }
        if (Has(path, "BUILDING", "CONSTRUCT", "PYRAMID", "WRECKS"))
        {
            p = FlatScaleY(HalveScaleAbove(p, 1.1)) with { MaxXZRotation = 0, MinAngle = 0, MaxAngle = 10 };
            if (p.FlatDensity > 0.002)
            {
                p = p with { FlatDensity = Put(Rand(0.0016, 0.0024)) };
            }
        }
        if (path.Contains("TALLGRASSBILLBOARD", StringComparison.Ordinal)) // old tall grass
        {
            p = CapScaleY(p, 1.2, (0.9, 1.0), (1.0, 1.2));
            if (p.MaxScale > 1)
            {
                p = SetScale(p, (0.4, 0.6), (0.6, 1));
            }
        }
        else if (path.Contains("TALLGRASS", StringComparison.Ordinal)) // worlds part 2 giant plants, not grass
        {
            p = CapScaleY(p, 1.1, (0.9, 1.0), (1.0, 1.1));
            if (p.MaxScale > 1.2)
            {
                p = SetScale(p, (0.4, 0.8), (0.8, 1.2));
            }
        }
        if (Has(path, "SMALLTREE3", "RAINFOREST/LARGEPLANT/LARGEPLANT1"))
        {
            if (p.MaxScaleY > 1.3)
            {
                p = SetScaleY(p, (0.9, 1.0), (1.0, 1.3));
            }
            else if (p.MaxScale > 1.1)
            {
                p = SetScale(p, (0.4, 0.8), (0.8, 1.1));
            }
            p = p with { MaxAngle = 10 };
        }
        if (path.Contains("MEDIUMPROP01", StringComparison.Ordinal)) // original rock
        {
            p = CapScaleY(p, 1.1, (0.9, 1.0), (1.0, 1.1));
            if (p.MaxScale > 1)
            {
                p = SetScale(p, (0.4, 0.6), (0.6, 1));
            }
            p = p with { MaxAngle = 10 };
            if (p.MaxYRotation == 0)
            {
                p = p with { MaxYRotation = 180 };
            }
        }
        if (path.Contains("MOUTHROCK", StringComparison.Ordinal))
        {
            p = CapScaleY(p, 1.1, (0.8, 1.0), (1.0, 1.1));
            if (p.MaxScale > 0.45)
            {
                p = SetScale(p, (0.15, 0.2), (0.2, 0.45));
            }
        }
        if (path.Contains("PAGODA", StringComparison.Ordinal))
        {
            p = CapScaleY(p, 1.1, (0.8, 1.0), (1.0, 1.1));
            if (p.MaxScale > 1.5)
            {
                p = SetScale(p, (0.5, 1.0), (1.0, 1.5));
            }
        }
        return p;
    }

    private Prop BiggerSmallTrees(Prop p, Context c)
    {
        string path = PathOf(p);
        if (p.MaxScale >= 1.2 || !Has(path, TreeWords) || path.Contains("LARGEFIR01", StringComparison.Ordinal))
        {
            return p;
        }
        double factor = SizeFactor("bigger_small_trees", 3.0);
        if (Odds("bigger_small_trees.medium"))
        {
            return SetScale(p, (1.2, 1.6), (1.6, 2.0), factor);
        }
        return Odds("bigger_small_trees.large") ? SetScale(p, (2.0, 2.5), (2.5, 3.0), factor) : p;
    }

    private Prop GiantTrees(Prop p, Context c)
    {
        string path = PathOf(p);
        return c.IsFar && PlacementOf(p) == "FLORACLUMP" && Has(path, TreeWords) && !path.Contains("LARGEFIR01", StringComparison.Ordinal)
               && p.FlatDensity < 0.1 && Odds("giant_trees.tree")
            ? SetScale(p, (20, 25), (25, 30), SizeFactor("giant_trees", 35.0))
            : p;
    }

    private Prop SwapFarProp(Prop p, (double, string)[] swaps)
    {
        if (FirstChance(swaps) is not { } model)
        {
            return p;
        }
        p = WithModel(p, model);
        if (model == HugeRockRing)
        {
            p = CapScaleY(p, 1.3, (0.8, 1.0), (1.0, 1.3));
            if (p.MaxScale > 30)
            {
                p = SetScale(p, (5, 18), (18, 30));
            }
        }
        return SwappedTreeTidy(p);
    }

    private Prop TreeVariety(Prop p, Context c)
    {
        string path = PathOf(p);
        if (path.Contains("HQFROZEN/FOLIAGE/LARGETREEBARE.SCENE.MBIN", StringComparison.Ordinal) && Odds("tree_variety.bare_oak"))
        {
            p = WithModel(p, LargeOak);
        }
        if (path.Contains("LARGEPLANT03", StringComparison.Ordinal) && Odds("tree_variety.curved_oak")) // jank curved original tree
        {
            p = WithModel(p, LargeOak);
        }
        if (path.Contains("HQTREES", StringComparison.Ordinal) && !path.Contains("CUSTOMMODELS", StringComparison.Ordinal) && c.IsFar
            && Odds("tree_variety.distant_oak"))
        {
            p = WithModel(p, LargeOak);
        }
        if (path.Contains("ALPINE/LARGEPLANT/MEDIUMDEADTREE01", StringComparison.Ordinal))
        {
            if (Odds("tree_variety.alpine_oak"))
            {
                p = WithModel(p, LargeOak);
            }
            p = CapScaleY(CapTilt(p, 10), 1.3, 1.1, 1.3);
        }
        if (PathOf(p).Contains("RAINFOREST", StringComparison.Ordinal))
        {
            if (Odds("tree_variety.rainforest_oak"))
            {
                p = WithModel(p, LargeOak);
            }
            p = SwappedTreeTidy(p, 0.9, 1.0, 1.3);
        }
        if (PathOf(p).Contains("UMBRELLA", StringComparison.Ordinal))
        {
            if (Odds("tree_variety.umbrella_prism"))
            {
                p = WithModel(p, PrismTree);
            }
            p = CapScaleY(CapTilt(p, 10), 1.1, (0.8, 1.0), (1.0, 1.1));
            if (p.MaxScale > 2)
            {
                p = SetScale(p, (1.2, 1.5), (1.5, 2));
            }
        }
        if (PathOf(p).Contains("COMET01", StringComparison.Ordinal))
        {
            if (Odds("tree_variety.comet_prism"))
            {
                p = WithModel(p, PrismTree);
            }
            p = CapScaleY(CapTilt(p, 10), 1.1, (0.8, 1.0), (1.0, 1.1));
            if (p.MaxScale > 1.5)
            {
                p = SetScale(p, (1.0, 1.2), (1.2, 1.5));
            }
        }
        if (c.List == PropCategory.DistantObjects)
        {
            if (PathOf(p).Contains("LARGEARCH", StringComparison.Ordinal) && Odds("tree_variety.arch"))
            {
                p = SwapFarProp(p, ArchSwaps);
            }
            if (PathOf(p).Contains("LARGEARCH", StringComparison.Ordinal) && c.Biome.Contains("SWAMP", StringComparison.Ordinal))
            {
                p = SwapFarProp(p, SwampArchSwaps);
            }
            if (PathOf(p).Contains("STRAIGHTTREELARGE", StringComparison.Ordinal) && Odds("tree_variety.straight")) // always-green swamp tree
            {
                p = SwapFarProp(p, ArchSwaps);
            }
        }
        path = PathOf(p);
        if (Has(c.Biome, "DEAD", "FROZEN", "SUBZERO") && !path.Contains("CUSTOMMODELS", StringComparison.Ordinal)) // leafless trees in cold/dead biomes
        {
            bool tree = path.Contains("TREE", StringComparison.Ordinal);
            bool lush = tree && Has(path, "DEAD", "HQTREES", "COMMON/TREES/MEDIUMTREE1", "HUGERINGTREE", "RAINFOREST", "TOXIC",
                "RADIOACTIVE", "ALPINE", "NEVADA");
            bool frozen = tree && path.Contains("FROZEN/LARGEPROPS/LARGETREE", StringComparison.Ordinal);
            if ((lush && Odds("tree_variety.leafless")) || (!lush && frozen && Odds("tree_variety.frozen_leafless")))
            {
                p = CapScaleY(CapTilt(WithModel(p, NoLeavesTree), 10), 1.3, 1.1, 1.3);
            }
        }
        path = PathOf(p);
        if (Has(path, "LARGEPLANTS/DEADTREE01", "LARGEMANGROVE", "LARGEPLANT01", "MEDIUMTREE2", "HUGERINGTREE"))
        {
            if (!Odds("tree_variety.medium"))
            {
                if (Has(path, "LARGEPLANTS/DEADTREE01", "LARGEMANGROVE", "LARGEPLANT01"))
                {
                    if (p.MaxScale > 1.1)
                    {
                        p = p with { MinScale = 0.7, MaxScale = 1.1 };
                    }
                    p = p with { MinAngle = 0, MaxAngle = 10 };
                }
            }
            else
            {
                p = WithModel(p, MediumTree1);
            }
            p = CapScaleY(CapTilt(p, 10), 1.3, 1.1, 1.3);
        }
        if (PathOf(p).Contains("JUNGLE/LARGE/LARGETREE", StringComparison.Ordinal) && p.MaxScale > 8) // huge jungle trees
        {
            p = WithModel(p, Chance(0.8) ? HqTree : MediumTree1);
        }
        return p;
    }
}
