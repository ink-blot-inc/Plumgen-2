namespace Plumgen.Core.Validation;

/// <summary>one option in the validation dialog.</summary>
/// <param name="Key">the name the rules and the settings file use, e.g. "improved_grass".</param>
/// <param name="Group">the heading it's under in the window.</param>
/// <param name="IsDefault">ticked unless the user changed it.</param>
/// <param name="IsRequired">always runs (crash fixes): can't be unticked.</param>
public sealed record ValidationOption(string Key, string Group, string Label, string Help, bool IsDefault, bool IsRequired);

/// <summary>validation options in display order. randomized changes are disabled by default.</summary>
public static class ValidationOptions
{
    public const string Required = "required";
    public const string AddTrees = "add_trees";
    public const string AddGrass = "add_grass";
    public const string AddFlowers = "add_flowers";

    public const string Vlo = "vlo";
    public const double DefaultVloMultiplier = 2;

    public static ValidationParameter VloSize { get; } = new("vlo.multiplier", Vlo, "Size multiplier", DefaultVloMultiplier, 1, 10, 0);

    /// <summary>the groups, in order.</summary>
    public static IReadOnlyList<string> Groups { get; } =
    [
        "Always (prevents crashes)",
        "Add props (runs first)",
        "Large biomes (VLO)",
        "Fixes (recommended)",
        "Fixes (optional)",
        "Variety (random)",
        "Density",
        "If the game crashes",
        "Risky",
    ];

    public static IReadOnlyList<ValidationOption> All { get; } =
    [
        new("required", "Always (prevents crashes)", "Crash fixes",
            "Sets DestroyableByShip to TRUE for Objects and Detail Objects. Hides CRYSTALTINY props by setting Coverage and FlatDensity to 0. Both fixes prevent crashes.",
            true, true),
        new("add_trees", "Add props (runs first)", "Add trees",
            "Can add a landmark tree or a large distant tree to suitable biomes. Adjust the chances separately in Advanced Settings.",
            false, false),
        new("add_grass", "Add props (runs first)", "Add grass",
            "Adds grass and flowers to biomes with trees or sparse grass. Also gives leafless trees their leaves back.",
            false, false),
        new("add_flowers", "Add props (runs first)", "Add flowers",
            "Can add flowers to Detail Objects if the biome has grass with the GRASS placement.",
            false, false),
        new(Vlo, "Large biomes (VLO)", "Enlarge biome props",
            "Enlarges trees, rocks and other props based on their measured size. Larger props spawn less often. Objects and Detail Objects grow up to 3×. Grass and unknown models keep their size.",
            false, false),
        new("improved_grass", "Fixes (recommended)", "Improved grass (better performance at far draw distances)",
            "For NEWCROSSGRASS, NEWLUSHGRASS and BUBBLELUSHGRASS with the GRASS placement, halves height and density, doubles width and sets full coverage. Skips grass that’s already flat and wide.",
            true, false),
        new("underwater", "Fixes (recommended)", "Fix steep weird props",
            "Limits the slope to 30° for Single underwater props and 20° for crystals. Reduces coverage for dense underwater props.",
            true, false),
        new("trees_instanced", "Fixes (recommended)", "Trees as 'Instanced'",
            "HQ, medium, large, woodland, rainforest and alpine trees use the Instanced type.",
            true, false),
        new("random_facing", "Fixes (recommended)", "Random facing",
            "Changes MaxYRotation from 0 to 180 for plants, trees, rocks and detail objects so they can face different directions.",
            true, false),
        new("upright", "Fixes (recommended)", "Keep tall props upright",
            "Sets MaxXZRotation to 0 to prevent tilting and limits ScaleY to 1.3 for trees and other tall props.",
            true, false),
        new("fix_oversized", "Fixes (recommended)", "Fix oversized props",
            "Halves the size of oversized objects, detail objects and some unusual props. Reduces density and slope limits for volcanoes and large shards.",
            true, false),
        new("move_far_grass", "Fixes (recommended)", "Move grass and flowers to Detail Objects",
            "Grass, flowers and gravel patches in Distant Objects or Landmarks move to Detail Objects.",
            true, false),
        new("crash_prone", "Fixes (recommended)", "Fix walkers and lava gems",
            "Sets walkers and lava gems to the Single type at low density to prevent crashes.",
            true, false),
        new("replace_buggy", "Fixes (recommended)", "Replace buggy models",
            "Replaces models that flicker, disappear or have collision issues with similar models. For example, FLORALTREE01 becomes MEDIUMTREE1.",
            true, false),
        new("inactive_placements", "Fixes (optional)", "Fix inactive placements",
            "Restores inactive placements such as FORESTX and misspellings such as SPARSECUMP to FOREST and SPARSECLUMP. Leave this off if the mod uses these names to hide props.",
            false, false),
        new("thin_grass_placed", "Fixes (optional)", "Thin out non-grass props placed as grass",
            "Reduces density by a factor of 2 to 5 for non-grass props that use GRASS or GRASSCLUMP.",
            false, false),
        new("tree_variety", "Variety (random)", "Improve misc. planet variety",
            "Can replace trees, cacti and distant arches with other models. Also adjusts size and tilt for certain props. Set the chance of each replacement in Advanced Settings.",
            false, false),
        new("grass_variety", "Variety (random)", "Swap some grass",
            "Replaces some grass with other varieties, including jungle grass and glowing grass.",
            false, false),
        new("ruins_variety", "Variety (random)", "Thin out ruins",
            "Halves the density of ruins and replaces a few with desolate trees.",
            false, false),
        new("leaning", "Variety (random)", "Lean some ruins and rocks",
            "Sets MaxYRotation to 5 for some ruins, mouth rocks and other props. Also halves the density of mouth rocks.",
            false, false),
        new("huge_props", "Variety (random)", "Thin out huge cluttered props",
            "Randomly reduces the size or density of distant props with a MaxScale of 19 or more.",
            false, false),
        new("shrink_oversized", "Variety (random)", "Shrink oversized props (random sizes)",
            "Randomly reduces the size and density of props such as living ship parts, tentacles, buildings, tall grass and pagodas.",
            false, false),
        new("distant_buildings", "Variety (random)", "Spread out distant buildings",
            "Gives distant buildings, wrecks and volcanoes a randomly chosen low density so they appear less often.",
            false, false),
        new("bigger_small_trees", "Variety (random)", "Bigger small trees",
            "Enlarges small trees by a random amount after Constrain applies its size limits.",
            false, false),
        new("giant_trees", "Variety (random)", "A few giant trees",
            "Gives eligible distant trees and landmarks separate chances to grow after Constrain. A later size change can replace an earlier one.",
            false, false),
        new("increase_density", "Density", "Increase density of sparse props",
            "By default, each eligible object or landmark has an 80% chance of moving halfway toward its target density.",
            false, false),
        new("constrain_DistantObjects", "If the game crashes", "Constrain Distant Objects",
            "Caps coverage, density and size per placement.",
            false, false),
        new("constrain_Landmarks", "If the game crashes", "Constrain Landmarks",
            "Caps coverage, density and size per placement.",
            false, false),
        new("constrain_Objects", "If the game crashes", "Constrain Objects",
            "Caps coverage, density and size per placement.",
            false, false),
        new("constrain_DetailObjects", "If the game crashes", "Constrain Detail Objects",
            "Limits coverage by placement and reduces it for dense Single props.",
            false, false),
        new("single_type", "Risky", "Buildings and big props as 'Single'",
            "Sets distant buildings, sentinels, walkers, shards and volcanoes to the Single type. This can make props disappear or crash the game.",
            false, false),
    ];

    private static readonly Dictionary<string, ValidationOption> ByKey = All.ToDictionary(option => option.Key, StringComparer.Ordinal);

    /// <summary>the option with this key (null: none).</summary>
    public static ValidationOption? Find(string key) => ByKey.GetValueOrDefault(key);

    /// <summary>initial selection and defaults restored by reset.</summary>
    public static IReadOnlySet<string> DefaultKeys { get; } = All.Where(option => option.IsDefault).Select(option => option.Key).ToHashSet(StringComparer.Ordinal);

    /// <summary>what always runs, ticked or not.</summary>
    public static IReadOnlySet<string> RequiredKeys { get; } = All.Where(option => option.IsRequired).Select(option => option.Key).ToHashSet(StringComparer.Ordinal);
}
