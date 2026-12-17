using System.Globalization;
using Plumgen.Core.Biomes;
using Plumgen.Core.Common;
using Plumgen.Core.Generation;
using Plumgen.Core.Preview;

namespace Plumgen.Core.Validation;

/// <summary>counts changed props per rule and affected biomes for rules that add vegetation.</summary>
/// <param name="Counts">in the order the options first changed something.</param>
public sealed record ValidationReport(IReadOnlyList<(string Key, int Count)> Counts)
{
    public bool ChangedAnything => Counts.Count > 0;

    /// <summary>formats validation counts in descending order.</summary>
    public string Summary() => string.Join(", ", Counts
        .Select((entry, order) => (entry, order))
        .OrderByDescending(item => item.entry.Count).ThenBy(item => item.order)
        .Select(item => $"{ValidationOptions.Find(item.entry.Key)?.Label ?? item.entry.Key} ({item.entry.Count})"));
}

/// <summary>
/// applies fixes in <see cref="Rules"/> order. grass resizing must precede the size limit for detail props. preserve
/// rounding in <see cref="Put"/> and the sequence of random draws so seeded validation matches plumgen 1.
/// </summary>
public sealed partial class BiomeValidator
{
    private readonly PythonRandom _random;
    private readonly ValidationSettings _settings;
    private readonly (string Key, Func<Prop, Context, Prop> Fix)[] _rules;
    private readonly double _vloMultiplier;

    private readonly PreviewReference _measurements;

    public BiomeValidator(PythonRandom random, ValidationSettings settings,
        double vloMultiplier = ValidationOptions.DefaultVloMultiplier, PreviewReference? measurements = null)
    {
        if (!double.IsFinite(vloMultiplier) || vloMultiplier < ValidationOptions.VloSize.Low || vloMultiplier > ValidationOptions.VloSize.High)
        {
            throw new ArgumentOutOfRangeException(nameof(vloMultiplier));
        }
        _vloMultiplier = vloMultiplier;
        _measurements = measurements ?? PreviewReference.Empty;
        _random = random;
        _settings = settings;
        _rules = Rules();
    }

    /// <summary>additional inputs for a validation rule.</summary>
    /// <param name="List">the list the prop is in.</param>
    /// <param name="Biome">the biome's name in upper case.</param>
    private sealed record Context(PropCategory List, string Biome)
    {
        public bool IsFar => List is PropCategory.DistantObjects or PropCategory.Landmarks;
    }

    // the order

    // (option key, fix): the order they run in. one option can have several fixes at different points
    private (string Key, Func<Prop, Context, Prop> Fix)[] Rules() =>
    [
        ("inactive_placements", FixInactivePlacement),
        ("huge_props", HugeProps),
        ("underwater", Underwater),
        ("leaning", Leaning),
        ("trees_instanced", TreesInstanced),
        ("grass_variety", GrassVariety),
        ("ruins_variety", RuinsVariety),
        ("random_facing", RandomFacing),
        ("upright", Upright),
        ("distant_buildings", DistantBuildings),
        ("tree_variety", TreeVarietyEarly),
        ("single_type", SingleType),
        ("improved_grass", BubbleLushDensity),
        ("grass_variety", CrossGrassToNew),
        ("thin_grass_placed", ThinGrassPlaced),
        ("improved_grass", ImprovedGrass),
        ("fix_oversized", FixOversized),
        ("move_far_grass", MoveFarGrass),
        ("crash_prone", CrashProne),
        ("shrink_oversized", ShrinkOversized),
        ("replace_buggy", ReplaceBuggy),
        ("tree_variety", TreeVariety),
        (Constrain, ConstrainProp), // limits first, then 'increase density' works on the limited values
        ("increase_density", IncreaseDensity),
        ("bigger_small_trees", BiggerSmallTreesEarly), // tree sizes after 'constrain', so it doesn't shrink them again
        ("giant_trees", GiantTreesEarly),
        ("bigger_small_trees", BiggerSmallTrees),
        ("giant_trees", GiantTrees),
        (ValidationOptions.Required, RequiredFixes), // apply mandatory crash fixes last so subsequent rules cannot reverse them.
    ];

    // 'constrain' is one fix with one checkbox per list: "constrain_landmarks" etc.
    private const string Constrain = "constrain";

    private static string ConstrainKey(PropCategory list) => $"constrain_{list}";

    /// <summary>
    /// adds vegetation from <paramref name="template"/> before applying selected rules. mandatory crash fixes run
    /// last.
    /// </summary>
    /// <param name="template">needed for 'add trees / grass / flowers' only (null: none of them may be ticked).</param>
    /// <param name="modelsFor">the models 'add grass / flowers' may pick from (like '+ add').</param>
    public ValidationReport Validate(IReadOnlyList<Biome> biomes, IReadOnlySet<string> ticked, BiomeTemplate? template,
        Func<PropCategory, IReadOnlyList<string>> modelsFor)
    {
        var enabled = new HashSet<string>(ticked, StringComparer.Ordinal);
        enabled.UnionWith(ValidationOptions.RequiredKeys);
        var counts = new Counts();

        AddProps(biomes, enabled, template, modelsFor, counts);

        // only split the pass for vlo. otherwise preserve the seeded per-prop rule order.
        bool enlarge = enabled.Contains(ValidationOptions.Vlo) && _vloMultiplier > 1 && _measurements != PreviewReference.Empty;
        int split = enlarge ? Array.FindIndex(_rules, rule => rule.Key == Constrain) : _rules.Length;
        bool Enabled((string Key, Func<Prop, Context, Prop> Fix) rule) => rule.Key != ValidationOptions.Required &&
            (enabled.Contains(rule.Key) || (rule.Key == Constrain &&
                Enum.GetValues<PropCategory>().Any(list => enabled.Contains(ConstrainKey(list)))));
        var rules = _rules.Take(split).Where(Enabled).ToArray();
        var afterGrowth = _rules.Skip(split).Where(Enabled).ToArray();
        var last = _rules.Where(rule => rule.Key == ValidationOptions.Required).ToArray();

        foreach (Biome biome in biomes)
        {
            var moving = RunRules(biome, rules, enabled, counts);
            MoveToDetailObjects(biome, moving);
            if (enlarge)
            {
                var enlarged = ApplyVlo(biome);
                counts.Add(ValidationOptions.Vlo, enlarged.Count);
                RunRules(biome, afterGrowth, enabled, counts, enlarged);
            }
            RunRules(biome, last, enabled, counts);
        }
        return counts.Report();
    }

    // every rule on every prop, counting the changes. returns the props 'move grass and flowers' changed
    private static List<(PropCategory From, int Index)> RunRules(Biome biome, IReadOnlyList<(string Key, Func<Prop, Context, Prop> Fix)> rules,
        IReadOnlySet<string> enabled, Counts counts, HashSet<Prop>? grown = null)
    {
        var moving = new List<(PropCategory, int)>();
        foreach (PropCategory list in CategoryOrder)
        {
            var context = new Context(list, biome.Name.ToUpperInvariant());
            List<Prop> props = biome.PropsIn(list);
            for (int index = 0; index < props.Count; index++)
            {
                Prop prop = props[index];
                bool enlarged = grown?.Contains(prop) == true;
                foreach ((string ruleKey, Func<Prop, Context, Prop> fix) in rules)
                {
                    string key = ruleKey;
                    // avoid stacking growth or undoing the density reduction.
                    if (enlarged && key is "bigger_small_trees" or "giant_trees" or "increase_density")
                    {
                        continue;
                    }
                    if (key == Constrain)
                    {
                        key = ConstrainKey(list);
                        if (!enabled.Contains(key))
                        {
                            continue;
                        }
                    }
                    Prop fixedProp = fix(prop, context);
                    if (fixedProp != prop)
                    {
                        counts.Add(key, 1);
                        if (key == "move_far_grass")
                        {
                            moving.Add((list, index));
                        }
                    }
                    prop = fixedProp;
                }
                props[index] = prop;
            }
        }
        return moving;
    }

    // 'move grass and flowers to detail objects': out of their far list, to the end of detail objects
    private static void MoveToDetailObjects(Biome biome, List<(PropCategory From, int Index)> moving)
    {
        var moved = moving.Select(move => biome.PropsIn(move.From)[move.Index]).ToList();
        foreach ((PropCategory from, int index) in moving.OrderByDescending(move => move.Index))
        {
            biome.PropsIn(from).RemoveAt(index);
        }
        biome.DetailObjects.AddRange(moved);
    }

    // traversal order determines which prop consumes each random draw.
    private static readonly PropCategory[] CategoryOrder =
        [PropCategory.DistantObjects, PropCategory.Landmarks, PropCategory.Objects, PropCategory.DetailObjects];

    // preserve the first occurrence of each rule when tallying changes.
    private sealed class Counts
    {
        private readonly List<(string Key, int Count)> _counts = [];

        public void Add(string key, int count)
        {
            if (count == 0)
            {
                return;
            }
            int index = _counts.FindIndex(entry => entry.Key == key);
            if (index < 0)
            {
                _counts.Add((key, count));
            }
            else
            {
                _counts[index] = (key, _counts[index].Count + count);
            }
        }

        public ValidationReport Report() => new(_counts);
    }

    // small helpers

    /// <summary>
    /// format intermediate values with the legacy precision so later rules see the same rounded input.
    /// </summary>
    private static double Put(double value) =>
        value == Math.Floor(value) ? value + 0.0 : double.Parse(PythonText.FormatG(value), CultureInfo.InvariantCulture);

    // the model path in upper case with '/' only, so 'common/trees' also matches 'common\trees'
    private static string PathOf(Prop p) => p.ModelPath.ToUpperInvariant().Replace('\\', '/');

    private static string PlacementOf(Prop p) => p.Placement.ToUpperInvariant();

    private static bool Has(string text, params string[] words) => words.Any(word => text.Contains(word, StringComparison.Ordinal));

    private static bool IsSingle(Prop p) => p.Type == PropType.Single;

    private double Setting(string key) => _settings[key];

    private double Rand(double low, double high) => _random.Uniform(low, high);

    private bool Chance(double probability) => _random.NextDouble() < probability;

    // keep the original random sequence for rules with certain outcomes.
    private bool Odds(string key)
    {
        double percent = Setting(key);
        return percent >= 100 || (percent > 0 && Chance(percent / 100));
    }

    // (probability, value) pairs tried in order, each with a new random number; null if none hits
    private string? FirstChance(params (double Probability, string Value)[] options)
    {
        foreach ((double probability, string value) in options)
        {
            if (Chance(probability))
            {
                return value;
            }
        }
        return null;
    }

    // scale the range so its upper bound matches the configured size limit.
    private double SizeFactor(string option, double defaultBiggest) => Setting($"{option}.size") / defaultBiggest;

    // sample the lower and upper scale bounds separately and apply the same factor to both.
    private Prop SetScale(Prop p, (double Low, double High) min, (double Low, double High) max, double factor = 1)
    {
        double minScale = Put(Rand(min.Low * factor, min.High * factor));
        double maxScale = Put(Rand(max.Low * factor, max.High * factor));
        return p with { MinScale = minScale, MaxScale = maxScale };
    }

    private Prop SetScaleY(Prop p, (double Low, double High) min, (double Low, double High) max)
    {
        double minScaleY = Put(Rand(min.Low, min.High));
        double maxScaleY = Put(Rand(max.Low, max.High));
        return p with { MinScaleY = minScaleY, MaxScaleY = maxScaleY };
    }

    private static Prop SetScaleY(Prop p, double min, double max) => p with { MinScaleY = Put(min), MaxScaleY = Put(max) };

    // resample the vertical scale if it exceeds the cap.
    private Prop CapScaleY(Prop p, double cap, (double Low, double High) min, (double Low, double High) max) =>
        p.MaxScaleY > cap ? SetScaleY(p, min, max) : p;

    private static Prop CapScaleY(Prop p, double cap, double min, double max) => p.MaxScaleY > cap ? SetScaleY(p, min, max) : p;

    private static Prop CapTilt(Prop p, double limit) => p.MaxXZRotation > limit ? p with { MaxXZRotation = Put(limit) } : p;

    private static Prop CapAngle(Prop p, double limit) => p.MaxAngle > limit ? p with { MinAngle = 0, MaxAngle = Put(limit) } : p;

    private static Prop HalveScaleAbove(Prop p, double limit)
    {
        if (p.MaxScale <= limit)
        {
            return p;
        }
        double low = p.MinScale / 2, high = p.MaxScale / 2;
        return p with { MinScale = Put(Math.Min(low, high)), MaxScale = Put(Math.Max(low, high)) };
    }

    private static Prop FlatScaleY(Prop p) => p with { MinScaleY = 1, MaxScaleY = 1 };

    // after a tree swap: at most a slight tilt, normal height
    private Prop SwappedTreeTidy(Prop p, double low = 0.8, double mid = 1.0, double high = 1.3) =>
        CapScaleY(CapTilt(p, 10), 1.3, (low, mid), (mid, high));

    private static Prop WithModel(Prop p, string model) => p with { ModelPath = model };

    // match python exponentiation. the result can differ from sqrt for an exponent of 0.5.
    private static double Power(double x, double y) => Math.Pow(x, y);
}
