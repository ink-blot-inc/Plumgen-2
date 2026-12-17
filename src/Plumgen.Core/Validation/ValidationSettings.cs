namespace Plumgen.Core.Validation;

/// <summary>numeric setting used by a validation rule.</summary>
/// <param name="Key">"option.name", e.g. "improved_grass.height".</param>
/// <param name="Option">the option it belongs to ("constrain": the 4 'constrain' ones).</param>
/// <param name="Danger">0 = safe; 1 = raising it can crash the game; 2 = very likely to.</param>
public sealed record ValidationParameter(string Key, string Option, string Label, double Default, double Low, double High, int Danger, bool Percentage = false, string? LegacyAmountKey = null);

/// <summary>
/// validation settings saved in <c>user_settings.json</c> ("validate_params"). each swap has its own probability.
/// </summary>
public sealed class ValidationSettings
{
    private static ValidationParameter Chance(string option, string key, string label, double percent) =>
        new($"{option}.{key}", option, label, percent, 0, 100, 0, Percentage: true, LegacyAmountKey: option + ".amount");

    public static IReadOnlyList<ValidationParameter> Parameters { get; } =
    [
        new("add_trees.landmark_chance", "add_trees", "Landmark tree per eligible biome", 33, 0, 100, 0, Percentage: true),
        new("add_trees.distant_chance", "add_trees", "Huge distant tree per eligible biome", 40, 0, 100, 1, Percentage: true),
        new("add_grass.max_sparse", "add_grass", "Fewer sparse grasses than", 3, 0, 20, 1),
        new("add_grass.min_trees", "add_grass", "Or at least this many trees", 2, 0, 20, 1),
        new("add_flowers.chance", "add_flowers", "Flowers per eligible biome", 100, 0, 100, 0, Percentage: true),
        new("improved_grass.height", "improved_grass", "Height (x current)", 0.5, 0.1, 2, 0),
        new("improved_grass.width", "improved_grass", "Width (x current)", 2, 0.5, 4, 0),
        new("improved_grass.density", "improved_grass", "Density (x current)", 0.5, 0.1, 2, 1),
        new("underwater.max_angle", "underwater", "Underwater: max angle", 30, 0, 90, 1),
        new("underwater.crystal_angle", "underwater", "Crystals: max spawn angle (MaxAngle)", 20, 0, 90, 0),
        new("upright.max_tilt", "upright", "Max tilt (MaxXZRotation)", 0, 0, 45, 0),
        new("upright.max_height", "upright", "Max height (MaxScaleY)", 1.3, 1, 3, 0),
        new("fix_oversized.detail_size", "fix_oversized", "Detail objects: halve above MaxScale", 1.8, 0.5, 10, 0),
        new("fix_oversized.object_size", "fix_oversized", "Objects: halve above MaxScale", 2.4, 0.5, 20, 0),
        new("fix_oversized.volcano_density", "fix_oversized", "Volcanoes/shards: halve above density", 0.008, 0, 0.1, 1),
        new("crash_prone.walker_density", "crash_prone", "Walkers: max density", 0.001, 0, 0.01, 1),
        new("crash_prone.lavagems_density", "crash_prone", "Lava gems: halve above density", 0.005, 0, 0.05, 1),
        Chance("tree_variety", "leafless_burnt", "Leafless → burnt tree", 20),
        Chance("tree_variety", "leafless_other", "Otherwise → jungle tree or oak", 13),
        Chance("tree_variety", "hq_mix", "HQ clumps, scale 5–20 → burnt or jungle tree", 30),
        Chance("tree_variety", "hq_oak", "Otherwise → oak", 7),
        Chance("tree_variety", "large_hq_oak", "HQ clumps, scale 20+ → oak", 7),
        Chance("tree_variety", "medium_jungle", "Sparse medium tree 1 → jungle tree", 15),
        Chance("tree_variety", "desolate", "Sparse cacti, dracaena or rainforest → desolate tree", 15),
        Chance("tree_variety", "bare_oak", "Bare frozen HQ tree → oak", 66),
        Chance("tree_variety", "curved_oak", "Large plant 03 → oak", 33),
        Chance("tree_variety", "distant_oak", "HQ tree (distant or landmark) → oak", 15),
        Chance("tree_variety", "alpine_oak", "Dead alpine tree → oak", 40),
        Chance("tree_variety", "rainforest_oak", "Rainforest tree → oak", 25),
        Chance("tree_variety", "umbrella_prism", "Umbrella tree → prism tree", 70),
        Chance("tree_variety", "comet_prism", "Comet 01 → prism tree", 60),
        Chance("tree_variety", "arch", "Try a distant arch replacement", 80),
        Chance("tree_variety", "straight", "Try a straight tree replacement", 80),
        Chance("tree_variety", "leafless", "Lush tree in cold or dead biome → leafless", 40),
        Chance("tree_variety", "frozen_leafless", "Frozen tree in cold or dead biome → leafless", 25),
        Chance("tree_variety", "medium", "Selected dead trees, mangroves and other trees → medium tree", 90),
        Chance("grass_variety", "detail", "Vary detail grass and small rocks", 100),
        Chance("grass_variety", "cross", "Cross grass → new cross grass", 25),
        Chance("ruins_variety", "tree", "Sparse ruins → desolate tree", 15),
        Chance("ruins_variety", "rare", "Otherwise → rare desolate prop", 8),
        Chance("leaning", "mouth_rock", "Mouth rocks", 50),
        Chance("leaning", "other", "Ruins, Voronoi trees, giant cubes and weird props", 30),
        new("increase_density.step", "increase_density", "Close this much of the gap to target density", 50, 0, 100, 1, Percentage: true),
        new("increase_density.share", "increase_density", "Chance per eligible sparse prop", 80, 0, 100, 1, Percentage: true),
        new("constrain.density", "constrain", "Density cap: density = target x sqrt(min(density/target, this))", 2, 1, 10, 2),
        new("constrain.size", "constrain", "Max size (x half the placement's usual)", 3, 0.5, 10, 0),
        Chance("bigger_small_trees", "medium", "Raise MaxScale to 1.6–2", 35),
        Chance("bigger_small_trees", "large", "Otherwise raise it to 2.5–3", 15),
        new("bigger_small_trees.size", "bigger_small_trees", "Size limit (ranges above assume 3)", 3, 1, 10, 0),
        Chance("giant_trees", "small", "Clump props → MaxScale 20–25", 4),
        Chance("giant_trees", "medium", "Clump props → MaxScale 25–30", 4),
        Chance("giant_trees", "large", "Clump props → MaxScale 30–35", 2),
        Chance("giant_trees", "tree", "Distant trees → MaxScale 25–30", 10),
        new("giant_trees.size", "giant_trees", "Size limit (ranges above assume 35)", 35, 5, 60, 0),
    ];

    private static readonly Dictionary<string, ValidationParameter> ByKey = Parameters.ToDictionary(p => p.Key, StringComparer.Ordinal);

    private readonly Dictionary<string, double> _changed;

    /// <param name="changed">the user's changes (key: value); unknown keys are left out, numbers kept within range.</param>
    public ValidationSettings(IReadOnlyDictionary<string, double>? changed = null) => _changed = Clean(changed);

    /// <summary>every setting at its default.</summary>
    public static ValidationSettings Defaults { get; } = new();

    /// <summary>the settings that differ from their default (what's saved).</summary>
    public IReadOnlyDictionary<string, double> Changed => _changed;

    /// <summary>configured value or the rule's default.</summary>
    public double this[string key] => _changed.TryGetValue(key, out double value) ? value : Find(key).Default;

    public static ValidationParameter Find(string key) =>
        ByKey.TryGetValue(key, out ValidationParameter? parameter) ? parameter : throw new ArgumentException($"No validation setting '{key}'.", nameof(key));

    private static Dictionary<string, double> Clean(IReadOnlyDictionary<string, double>? values)
    {
        var cleaned = new Dictionary<string, double>(StringComparer.Ordinal);
        if (values is null)
        {
            return cleaned;
        }
        foreach (ValidationParameter parameter in Parameters)
        {
            if (!values.TryGetValue(parameter.Key, out double value))
            {
                // older versions stored one multiplier per group. for instance, 150 meant
                // a 22.5% chance for a 15% rule. explicit per-rule values take precedence.
                if (parameter.LegacyAmountKey is not { } key || !values.TryGetValue(key, out double multiplier))
                {
                    continue;
                }
                value = parameter.Default * Math.Clamp(multiplier, 0, 300) / 100;
            }
            double inRange = Math.Clamp(value, parameter.Low, parameter.High);
            if (!double.IsNaN(inRange) && inRange != parameter.Default)
            {
                cleaned[parameter.Key] = inRange;
            }
        }
        return cleaned;
    }
}
