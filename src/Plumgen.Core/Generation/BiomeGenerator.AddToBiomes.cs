using Plumgen.Core.Biomes;

namespace Plumgen.Core.Generation;

// the biome's existing props determine which trees, grass and flowers validation can add.
public sealed partial class BiomeGenerator
{
    private const string HqTree = "MODELS/PLANETS/BIOMES/HQLUSH/HQTREES/HQTREEREF.SCENE.MBIN";
    private const string LargeOak = "MODELS/PLANETS/BIOMES/WOODLAND/LARGEPLANT/LARGEOAK1.SCENE.MBIN";
    private const string PrismTree = "CUSTOMMODELS/TREES_PRISM/MODELS/PLANETS/BIOMES/HQLUSH/HQTREES/HQTREEREF.SCENE.MBIN";

    // trees that 'add trees' looks for: "tree" in the path + one of these
    private static readonly string[] LushTreeWords =
        ["hqtrees", "alpine", "common/trees/mediumtree1", "hugeringtree", "frozen", "rainforest", "jungle", "toxic", "radioactive", "swamp", "woodland"];

    // trees that make 'add grass' add grass: any of the first, or "tree" + one of the second
    private static readonly string[] GrassTreeWords = ["hqtree", "mediumtree", "largetree", "alpine", "woodland", "rainforest"];
    private static readonly string[] GrassTreeBiomeWords = ["hugeringtree", "frozen", "jungle", "toxic", "radioactive", "swamp", "nevada"];

    // grass-like detail props that aren't placed as 'grass' (sparse)
    private static readonly string[] SparseGrassWords =
    [
        "bubblelushgrass", "crossgrass", "newlushgrass", "toxicgrass", "barrengrasslarge", "flower", "scrubgrass", "barrengrasssmall",
        "longaltgrass", "floralplantsmall02", "jungle/detail/tinyplants", "smallblueshrooms", "detail/noxiousgrass",
    ];

    // what 'add grass' adds
    private static readonly string[] GrassModelWords =
    [
        "bubblelushgrass", "crossgrass", "newlushgrass", "barrengrasslarge", "buttercup", "scabious", "yarrow", "scrubgrass",
        "barrengrasssmall", "longaltgrass", "floralplantsmall02", "decorativesmallflowers", "jungle/detail/tinyplants",
        "smallblueshrooms", "detail/noxiousgrass",
    ];

    private static readonly string[] FlowerModelWords = ["flower", "buttercup", "scabious", "yarrow", "foxglove", "floralplant"];

    // grass models that qualify a biome for tree additions
    private static readonly string[] TreeGrassWords = ["crossgrass", "newlushgrass", "bubblelushgrass", "toxicgrass"];

    /// <summary>adds eligible landmark and distant trees using settings from <paramref name="template"/>.</summary>
    /// <param name="modelsFor">available models by category. skip categories without models.</param>
    public void AddTrees(Biome biome, double landmarkChance, double distantChance, Func<PropCategory, IReadOnlyList<string>> modelsFor,
        BiomeTemplate template)
    {
        int[] before = CountsOf(biome);
        if (modelsFor(PropCategory.Landmarks).Count > 0)
        {
            AddLandmarkTree(biome, landmarkChance);
        }
        if (modelsFor(PropCategory.DistantObjects).Count > 0)
        {
            AddDistantTree(biome, distantChance);
        }
        FillNewProps(biome, before, template);
    }

    /// <summary>
    /// adds grass or flowers based on existing vegetation and restores leaves on bare trees. biomes with <c>GRASS</c>
    /// placement receive flowers instead.
    /// </summary>
    public void AddGrass(Biome biome, double maxSparse, double minTrees, Func<PropCategory, IReadOnlyList<string>> modelsFor, BiomeTemplate template)
    {
        int[] before = CountsOf(biome);
        IReadOnlyList<string> detailModels = modelsFor(PropCategory.DetailObjects);
        if (detailModels.Count > 0)
        {
            AddDetailGrass(biome, detailModels, maxSparse, minTrees);
        }
        FillNewProps(biome, before, template);
    }

    /// <summary>'add flowers': a flower detail object, for biomes with grass placed as 'grass' (flowers go with grass).</summary>
    public void AddFlowers(Biome biome, double chance, Func<PropCategory, IReadOnlyList<string>> modelsFor, BiomeTemplate template)
    {
        int[] before = CountsOf(biome);
        IReadOnlyList<string> detailModels = modelsFor(PropCategory.DetailObjects);
        if (detailModels.Count > 0 && HasGrassPlacedGrass(biome) && (chance >= 1 || random.NextDouble() < chance))
        {
            AddDetailModel(biome, ModelsWith(detailModels, FlowerModelWords));
        }
        FillNewProps(biome, before, template);
    }

    // trees

    // 33% (default) chance of a tree, if the biome has exactly 1 lush tree, fewer than 4 landmarks, dense grass and no
    // dense objects or landmarks
    private void AddLandmarkTree(Biome biome, double chance)
    {
        bool hasGrass = biome.DetailObjects.Any(detail => HasAny(PathOf(detail), TreeGrassWords));
        bool highDensity = biome.Objects.Concat(biome.Landmarks).Any(prop => prop.FlatDensity > 0.07);
        int lushTrees = biome.Landmarks.Count(landmark => IsLushTree(PathOf(landmark)));
        if (lushTrees != 1 || biome.Landmarks.Count >= 4 || !hasGrass || highDensity || random.NextDouble() >= chance)
        {
            return;
        }
        // each tree in turn: 30% hq tree, else 20% medium tree, else 15%...
        string? tree = null;
        foreach ((double odds, string model) in new[]
                 {
                     (0.30, HqTree), (0.20, "MODELS/PLANETS/BIOMES/COMMON/TREES/MEDIUMTREE1.SCENE.MBIN"),
                     (0.15, "MODELS/PLANETS/BIOMES/BURNT/BURNTREMIX/HUGETREE.SCENE.MBIN"),
                     (0.15, "MODELS/PLANETS/BIOMES/JUNGLE/LARGE/LARGETREE.SCENE.MBIN"), (0.50, LargeOak),
                 })
        {
            if (random.NextDouble() < odds)
            {
                tree = model;
                break;
            }
        }
        biome.Landmarks.Add(BlankProp(PropCategory.Landmarks, tree ?? PrismTree));
    }

    // 40% (default) chance of a huge hq tree, if there are no distant objects yet, a lush tree and 'grass' placed grass
    private void AddDistantTree(Biome biome, double chance)
    {
        bool hasLushTree = biome.Landmarks.Any(landmark => IsLushTree(PathOf(landmark)));
        bool hasGrass = biome.DetailObjects.Any(detail => HasAny(PathOf(detail), TreeGrassWords) && IsPlacedAsGrass(detail));
        if (hasLushTree && hasGrass && biome.DistantObjects.Count == 0 && random.NextDouble() < chance)
        {
            // start with a landmark and apply settings from the template.
            biome.DistantObjects.Add(BlankProp(PropCategory.Landmarks, HqTree));
        }
    }

    // grass and flowers

    private void AddDetailGrass(Biome biome, IReadOnlyList<string> detailModels, double maxSparse, double minTrees)
    {
        List<string> flowers = ModelsWith(detailModels, FlowerModelWords);
        if (biome.DetailObjects.Any(IsPlacedAsGrass))
        {
            AddDetailModel(biome, flowers);
            return;
        }
        int sparseGrass = biome.DetailObjects.Count(detail => HasAny(PathOf(detail), SparseGrassWords));
        int trees = biome.Landmarks.Concat(biome.DistantObjects).Count(prop => IsGrassTree(PathOf(prop)));
        if (trees < minTrees && sparseGrass >= maxSparse)
        {
            return; // grass is already dense enough and there is no canopy to fill.
        }
        // up to 4 picks, keeping newcrossgrass as soon as it comes up: it's the most likely grass
        if (AddDetailModel(biome, ModelsWith(detailModels, GrassModelWords), tries: 4, preferred: NewCrossGrass))
        {
            GrowLeaves(biome);
            AddDetailModel(biome, flowers);
        }
    }

    // grass was added: leafless trees get leaves (hq tree), and 10% of distant hq trees become oaks
    private void GrowLeaves(Biome biome)
    {
        foreach (List<Prop> props in new[] { biome.Landmarks, biome.DistantObjects })
        {
            for (int i = 0; i < props.Count; i++)
            {
                if (PathOf(props[i]).Contains("trees_noleaves", StringComparison.Ordinal))
                {
                    props[i] = props[i] with { ModelPath = HqTree };
                }
            }
        }
        for (int i = 0; i < biome.DistantObjects.Count; i++)
        {
            if (PathOf(biome.DistantObjects[i]).Contains("hqtree", StringComparison.Ordinal) && random.NextDouble() < 0.1)
            {
                biome.DistantObjects[i] = biome.DistantObjects[i] with { ModelPath = LargeOak };
            }
        }
    }

    // choose a detail model without duplicates or a second high-density grass. limit retries for a preferred model
    // and return false if no valid candidates remain.
    private bool AddDetailModel(Biome biome, List<string> models, int tries = 1, string? preferred = null)
    {
        List<string> allowed = AllowedDetailModels(models, biome);
        if (allowed.Count == 0)
        {
            return false;
        }
        string model = random.Choice(allowed);
        for (int i = 0; i < tries - 1 && model != preferred; i++)
        {
            model = random.Choice(allowed);
        }
        biome.DetailObjects.Add(BlankProp(PropCategory.DetailObjects, model));
        return true;
    }

    // a grass detail prop placed as 'grass' (not a flower: flowers can use that placement too)
    private static bool HasGrassPlacedGrass(Biome biome) =>
        biome.DetailObjects.Any(detail => IsPlacedAsGrass(detail) && PathOf(detail).Contains("grass", StringComparison.Ordinal)
                                          && !HasAny(PathOf(detail), FlowerModelWords));

    // helpers

    // the props added since 'before' (counts per list) get their settings from the template, like after '+ add'
    private void FillNewProps(Biome biome, int[] before, BiomeTemplate template)
    {
        foreach (PropCategory category in Enum.GetValues<PropCategory>())
        {
            List<Prop> props = biome.PropsIn(category);
            for (int i = before[(int)category]; i < props.Count; i++)
            {
                props[i] = FillOne(props[i], template).Prop;
            }
        }
    }

    private static int[] CountsOf(Biome biome) => Enum.GetValues<PropCategory>().Select(category => biome.PropsIn(category).Count).ToArray();

    // lower case, '/' only, so one check covers 'common/trees' and 'common\trees'
    private static string PathOf(Prop prop) => prop.ModelPath.ToLowerInvariant().Replace('\\', '/');

    private static bool HasAny(string path, string[] words) => words.Any(word => path.Contains(word, StringComparison.Ordinal));

    private static bool IsPlacedAsGrass(Prop prop) => prop.Placement.Equals("grass", StringComparison.OrdinalIgnoreCase);

    private static bool IsLushTree(string path) => path.Contains("tree", StringComparison.Ordinal) && HasAny(path, LushTreeWords);

    private static bool IsGrassTree(string path) =>
        HasAny(path, GrassTreeWords) || (path.Contains("tree", StringComparison.Ordinal) && HasAny(path, GrassTreeBiomeWords));

    // the models (from a list's models) whose path has one of the words
    private static List<string> ModelsWith(IReadOnlyList<string> models, string[] words) =>
        models.Where(model => model != "--" && HasAny(model.ToLowerInvariant().Replace('\\', '/'), words)).ToList();
}
