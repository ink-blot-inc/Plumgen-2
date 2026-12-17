using Plumgen.Core.Biomes;

namespace Plumgen.Core.Generation;

/// <summary>one potential prop in a generation preset.</summary>
/// <param name="Chance">% chance it's added (100 = always).</param>
/// <param name="Match">true: a prop that fits the biome's theme so far; false: any random prop of the list.</param>
/// <param name="Ruins">true: ruins (models with "ruins" in their path) may be picked.</param>
public sealed record GenerationSlot(int Chance = 100, bool Match = true, bool Ruins = false);

/// <summary>built-in density preset with generation slots for each prop category.</summary>
public sealed record DensityPreset(string Name, string Label, string Description, IReadOnlyDictionary<PropCategory, IReadOnlyList<GenerationSlot>> Slots);

/// <summary>
/// generation slots by category. each slot sets the probability of adding a prop and whether to match the biome's
/// theme.
/// </summary>
public static class GenerationSettings
{
    /// <summary>landmarks first: the biggest props (e.g. trees) set the biome's theme for the rest.</summary>
    public static IReadOnlyList<PropCategory> Order { get; } =
        [PropCategory.Landmarks, PropCategory.DistantObjects, PropCategory.Objects, PropCategory.DetailObjects];

    /// <summary>at most this many slots per list: more props = more crashes / lower fps in game.</summary>
    public const int MaxSlots = 12;

    public const string Custom = "custom";
    public const string CustomLabel = "Custom Density";
    public const string DefaultPreset = "medium";

    private static GenerationSlot S(int chance = 100, bool match = true, bool ruins = false) => new(chance, match, ruins);

    /// <summary>the built-in densities, in the order shown.</summary>
    public static IReadOnlyList<DensityPreset> Presets { get; } =
    [
        new("high", "High Density", "Adds the most props. Dense biomes can lower your frame rate.", new Dictionary<PropCategory, IReadOnlyList<GenerationSlot>>
        {
            [PropCategory.DistantObjects] = [S(25, ruins: true)],
            [PropCategory.Landmarks] = [S(), S(), S(), S(50), S(50, match: false, ruins: true), S(50, ruins: true)],
            [PropCategory.Objects] = [S(), S(), S(), S(50), S(50, match: false, ruins: true), S(50, ruins: true)],
            [PropCategory.DetailObjects] = [S(), S(), S(), S(), S(), S(), S(50), S(50, match: false, ruins: true), S(50, ruins: true), S(50, ruins: true)],
        }),
        new("medium", "Medium Density", "The default density matches PLUMGEN 1.2.", new Dictionary<PropCategory, IReadOnlyList<GenerationSlot>>
        {
            [PropCategory.DistantObjects] = [S(20)],
            [PropCategory.Landmarks] = [S(), S(), S(50, match: false, ruins: true), S(50, ruins: true)],
            [PropCategory.Objects] = [S(), S(), S(), S(50, ruins: true)],
            [PropCategory.DetailObjects] = [S(), S(), S(), S(), S(50, match: false, ruins: true), S(50, ruins: true)],
        }),
        new("low", "Low Density", "Uses fewer landmarks and objects than Medium Density.", new Dictionary<PropCategory, IReadOnlyList<GenerationSlot>>
        {
            [PropCategory.DistantObjects] = [S(20)],
            [PropCategory.Landmarks] = [S(), S(50, match: false, ruins: true), S(50, ruins: true)],
            [PropCategory.Objects] = [S(), S(), S(50, ruins: true)],
            [PropCategory.DetailObjects] = [S(), S(), S(), S(), S(50, match: false, ruins: true), S(50, ruins: true)],
        }),
    ];

    public static DensityPreset Preset(string name) => Presets.FirstOrDefault(p => p.Name == name) ?? Presets.Single(p => p.Name == DefaultPreset);

    /// <summary>a copy of the slots (so editing them doesn't change the original), with every list present.</summary>
    public static Dictionary<PropCategory, List<GenerationSlot>> Copy(IReadOnlyDictionary<PropCategory, IReadOnlyList<GenerationSlot>> slots) =>
        Enum.GetValues<PropCategory>().ToDictionary(category => category,
            category => (slots.TryGetValue(category, out IReadOnlyList<GenerationSlot>? list) ? list : []).Take(MaxSlots).ToList());

    /// <summary>the preset these slots equal (a built-in one's name), or null.</summary>
    public static string? MatchingPreset(IReadOnlyDictionary<PropCategory, List<GenerationSlot>> slots) =>
        Presets.FirstOrDefault(preset => SameSlots(slots, Copy(preset.Slots)))?.Name;

    public static bool SameSlots(IReadOnlyDictionary<PropCategory, List<GenerationSlot>> a, IReadOnlyDictionary<PropCategory, List<GenerationSlot>> b) =>
        Enum.GetValues<PropCategory>().All(category => a.GetValueOrDefault(category, []).SequenceEqual(b.GetValueOrDefault(category, [])));

    /// <summary>(always added, at most, on average) props of one list, e.g. (3, 6, 4.5).</summary>
    public static (int Always, int AtMost, double Average) Summarize(IReadOnlyList<GenerationSlot> slots) =>
        (slots.Count(s => s.Chance >= 100), slots.Count(s => s.Chance > 0), slots.Sum(s => s.Chance) / 100.0);
}

/// <summary>active density preset, generation slots and first-use dialog preference.</summary>
public sealed class GenerationConfig
{
    /// <summary>"high", "medium", "low" or "custom".</summary>
    public string Preset { get; set; } = GenerationSettings.DefaultPreset;

    /// <summary>the user's saved 'custom density' (null: none yet).</summary>
    public Dictionary<PropCategory, List<GenerationSlot>>? CustomSlots { get; set; }

    public bool ShowAtStart { get; set; } = true;

    /// <summary>the slots '+ new biome' uses: the preset's (or the custom density's).</summary>
    public Dictionary<PropCategory, List<GenerationSlot>> Slots =>
        Preset == GenerationSettings.Custom && CustomSlots is not null
            ? GenerationSettings.Copy(CustomSlots.ToDictionary(p => p.Key, p => (IReadOnlyList<GenerationSlot>)p.Value))
            : GenerationSettings.Copy(GenerationSettings.Preset(Preset).Slots);
}
