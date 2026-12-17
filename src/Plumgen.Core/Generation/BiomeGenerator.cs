using Plumgen.Core.Biomes;
using Plumgen.Core.Common;

namespace Plumgen.Core.Generation;

/// <summary>how '+ add' picks the new prop's model.</summary>
public enum AddMode
{
    /// <summary>one that fits the biome's theme (its props' model paths).</summary>
    Match,

    /// <summary>any random model of the list.</summary>
    Random,
}

/// <summary>
/// generates landmarks first to establish the theme, then samples the remaining slots. each model takes settings from
/// a matching template entry. identical props share density and coverage, and unmatched models are removed. seeded
/// runs reproduce the plumgen 1 sequence.
/// </summary>
public sealed partial class BiomeGenerator(PythonRandom random)
{
    public const string NewCrossGrass = "MODELS/PLANETS/BIOMES/COMMON/GRASS/NEWCROSSGRASS.SCENE.MBIN";

    // weight the first prop ten times as heavily as later matches so the theme stays consistent.
    private const int ThemeSeedWeight = 10;

    // multiple instances in one biome can cause severe frame drops or crashes.
    private static readonly string[] HighDensityGrass = ["crossgrass", "newlushgrass", "bubblelushgrass"];

    // two props exactly alike: their coverage and density are divided by one of these, to space them out
    private static readonly double[] Divisors = [1, 1.25, 1.5, 1.75, 2, 2.25, 3];

    /// <summary>
    /// blend mode replaces each model with a random template model in the same category after assigning spawn
    /// settings.
    /// </summary>
    public bool BlendMode { get; set; }

    /// <summary>initial prop with only a category and model assigned.</summary>
    public static Prop BlankProp(PropCategory category, string model = NewCrossGrass) =>
        new() { ModelPath = model, Placement = "WORDSTONE", TemplateCategory = category };

    // '+ new biome'

    /// <summary>
    /// generates <paramref name="name"/> from the configured slots and template. repeated models in
    /// <paramref name="modelsFor"/> carry more weight.
    /// </summary>
    public Biome Generate(string name, IReadOnlyDictionary<PropCategory, List<GenerationSlot>> slots,
        Func<PropCategory, IReadOnlyList<string>> modelsFor, BiomeTemplate template)
    {
        var biome = new Biome(name);
        var theme = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (PropCategory category in GenerationSettings.Order)
        {
            List<string> models = modelsFor(category).Where(model => model != "--").ToList();
            foreach (GenerationSlot slot in slots.GetValueOrDefault(category, []))
            {
                if (random.RandInt(1, 100) > slot.Chance) // draw once to decide whether to fill this slot.
                {
                    continue;
                }
                List<string> candidates = slot.Ruins ? models : models.Where(model => !IsRuin(model)).ToList();
                if (category == PropCategory.DetailObjects)
                {
                    candidates = AllowedDetailModels(candidates, biome);
                }
                if (PickModel(candidates, slot.Match, theme) is { } model) // draw 2: which model
                {
                    biome.PropsIn(category).Add(BlankProp(category, model));
                }
            }
        }
        FillFromTemplate(biome, template);
        return biome;
    }

    /// <summary>
    /// apply template settings before removing unmatched models. removing a prop during iteration can skip the next
    /// one and leave it with placeholder settings. distribute density across identical props.
    /// </summary>
    private void FillFromTemplate(Biome biome, BiomeTemplate template)
    {
        foreach (PropCategory category in Enum.GetValues<PropCategory>())
        {
            List<Prop> props = biome.PropsIn(category);
            var unmatched = new List<int>();
            for (int j = 0; j < props.Count; j++)
            {
                (Prop prop, bool matched) = FillOne(props[j], template);
                for (int earlier = 0; earlier < j; earlier++)
                {
                    if (SameSettings(prop, props[earlier]))
                    {
                        double coverageDivisor = random.Choice(Divisors);
                        double densityDivisor = random.Choice(Divisors);
                        prop = prop with { Coverage = prop.Coverage / coverageDivisor, FlatDensity = prop.FlatDensity / densityDivisor };
                    }
                }
                props[j] = prop;
                // drop the placeholder model from the distant object list.
                if (!matched || (category == PropCategory.DistantObjects && prop.ModelPath == NewCrossGrass))
                {
                    unmatched.Add(j);
                }
            }
            foreach (int index in Enumerable.Reverse(unmatched))
            {
                props.RemoveAt(index);
            }
        }
    }

    // choose a matching template entry at random. return false if the template lacks the model.
    private (Prop Prop, bool Matched) FillOne(Prop prop, BiomeTemplate template)
    {
        ValueList<Prop> rows = template.PropsUsingModel(prop.ModelPath);
        if (rows.Count == 0)
        {
            return (prop, false);
        }
        Prop filled = random.Choice(rows) with { Suggestions = rows };
        return (BlendMode ? Blend(filled, prop.TemplateCategory, template) : filled, true);
    }

    // blend mode: the model (and its type and tilt) of a random template prop of the same list
    private Prop Blend(Prop prop, PropCategory list, BiomeTemplate template)
    {
        IEnumerable<Prop> InList(PropCategory category) => template.Props.Where(row => row.TemplateCategory == category);
        List<Prop>? pool = list switch
        {
            // floating props as distant objects crash the game; newcrossgrass is the blank distant prop
            PropCategory.DistantObjects when !prop.ModelPath.Equals(NewCrossGrass, StringComparison.OrdinalIgnoreCase) && !prop.IsFloatingIsland =>
                InList(PropCategory.DistantObjects).Where(row => !row.IsFloatingIsland).ToList(),
            PropCategory.Landmarks when !prop.IsFloatingIsland => InList(PropCategory.Landmarks).ToList(),
            PropCategory.Objects => InList(PropCategory.Objects).ToList(),
            // other models on the 'grass' placement can crash the game
            PropCategory.DetailObjects when !prop.Placement.Equals("grass", StringComparison.OrdinalIgnoreCase) => InList(PropCategory.DetailObjects).ToList(),
            _ => null,
        };
        if (pool is not { Count: > 0 })
        {
            return prop;
        }
        Prop row = random.Choice(pool);
        // a dense 'single' prop crashes the game: those become 'instanced'
        PropType type = prop.FlatDensity > 0.04 && prop.Type == PropType.Single ? PropType.Instanced : row.Type;
        return prop with { ModelPath = row.ModelPath, Type = type, MaxXZRotation = row.MaxXZRotation };
    }

    private static bool SameSettings(Prop a, Prop b) => a with { Suggestions = ValueList<Prop>.Empty } == b with { Suggestions = ValueList<Prop>.Empty };

    // '+ add'

    /// <summary>
    /// adds one prop to <paramref name="category"/> using the selected model pool and template. returns false when
    /// no eligible model remains.
    /// </summary>
    public bool AddProp(Biome biome, PropCategory category, AddMode mode, IReadOnlyList<string> models, BiomeTemplate template)
    {
        List<string> candidates = models.Where(model => model != "--").ToList();
        if (category == PropCategory.DetailObjects)
        {
            candidates = AllowedDetailModels(candidates, biome); // no duplicates, at most one high-density grass
        }
        if (candidates.Count == 0)
        {
            return false;
        }
        string model;
        if (mode == AddMode.Match)
        {
            List<string> withoutRuins = candidates.Where(m => !IsRuin(m)).ToList();
            model = PickModel(withoutRuins.Count > 0 ? withoutRuins : candidates, match: true, ThemeOf(biome))!;
        }
        else
        {
            model = random.Choice(candidates);
        }
        // use the first prop as a fallback when the template lacks the chosen model. start with defaults for an empty
        // list.
        List<Prop> props = biome.PropsIn(category);
        Prop start = (props.Count > 0 ? props[0] : BlankProp(category)) with { ModelPath = model, Suggestions = ValueList<Prop>.Empty };
        props.Add(FillOne(start, template).Prop);
        return true;
    }

    // the biome's theme from the props it has now: the first counts most, like when it was made
    private static Dictionary<string, int> ThemeOf(Biome biome)
    {
        var theme = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (PropCategory category in new[] { PropCategory.Landmarks, PropCategory.DistantObjects, PropCategory.Objects, PropCategory.DetailObjects })
        {
            foreach (Prop prop in biome.PropsIn(category))
            {
                AddToTheme(theme, prop.ModelPath, theme.Count == 0 ? ThemeSeedWeight : 1);
            }
        }
        return theme;
    }

    // picking models

    /// <summary>
    /// the first prop establishes the theme. weight later candidates by the square of their path match score. sample
    /// uniformly when matching is disabled or the theme is empty.
    /// </summary>
    private string? PickModel(List<string> candidates, bool match, Dictionary<string, int> theme)
    {
        if (candidates.Count == 0)
        {
            return null;
        }
        if (match && theme.Count > 0)
        {
            double[] scores = candidates.Select(model => Math.Pow(ThemeScore(theme, model), 2)).ToArray();
            if (scores.Any(score => score > 0))
            {
                string fitting = random.Choices(candidates, scores);
                AddToTheme(theme, fitting, 1);
                return fitting;
            }
            // no candidate fits this theme at all: a random one
        }
        string model = random.Choice(candidates);
        if (theme.Count == 0)
        {
            AddToTheme(theme, model, ThemeSeedWeight);
        }
        return model;
    }

    private static int ThemeScore(Dictionary<string, int> theme, string model)
    {
        string lower = model.ToLowerInvariant();
        return theme.Where(pair => lower.Contains(pair.Key, StringComparison.Ordinal)).Sum(pair => pair.Value);
    }

    private static void AddToTheme(Dictionary<string, int> theme, string model, int weight)
    {
        foreach (string word in ThemeWords.Of(model).Distinct())
        {
            theme[word] = theme.GetValueOrDefault(word) + weight;
        }
    }

    /// <summary>always on: no two identical detail props, and at most one high-density grass per biome.</summary>
    private static List<string> AllowedDetailModels(IEnumerable<string> candidates, Biome biome)
    {
        var used = biome.DetailObjects.Select(prop => prop.ModelPath).ToHashSet(StringComparer.Ordinal);
        bool hasDenseGrass = used.Any(IsHighDensityGrass);
        return candidates.Where(model => !used.Contains(model) && !(hasDenseGrass && IsHighDensityGrass(model))).ToList();
    }

    private static bool IsHighDensityGrass(string model) =>
        HighDensityGrass.Any(name => model.Contains(name, StringComparison.OrdinalIgnoreCase));

    private static bool IsRuin(string model) => model.Contains("RUINS", StringComparison.OrdinalIgnoreCase);
}
