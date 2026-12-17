namespace Plumgen.Core.Generation;

/// <summary>maps model path keywords to related terms for choosing props that fit the biome's theme.</summary>
public static class ThemeWords
{
    // keyword order affects seeded generation.
    private static readonly (string Keyword, string[] Words)[] Themes =
    [
        ("toxic", ["toxic", "radioactive", "tallgrass", "rocks", "scrubbush", "fragments", "flower"]),
        ("scorched", ["scorched", "radioactive", "grass", "scrubbush", "fragments"]),
        ("radioactive", ["radioactive", "procshape1", "underwater", "grass", "scrubbush", "fragments", "flower"]),
        ("frozen", ["frozen", "grass", "flower"]),
        ("barren", ["barren", "rocks", "grass"]),
        ("dead", ["dead", "hugerock", "hugering", "boulder", "rocks", "fragments", "rocky"]),
        ("swamp", ["swamp", "grass", "rocks", "flower", "plants", "foliage", "mediumshroom", "smallshroom", "bush", "mosshut", "hqlush"]),
        ("mosshut", ["swamp", "grass", "rocks", "flower", "plants", "foliage", "mediumshroom", "smallshroom", "bush", "mosshut", "hqlush"]),
        ("lava", ["lava", "scorched", "rocks", "grass", "bush"]),
        ("alien", ["alien", "grass", "rocks", "flower", "plants", "foliage", "tree1"]),
        ("alpine", ["alpine", "grass", "rocks", "flower", "plants", "foliage", "tree1"]),
        ("crystal", ["crystal", "grass", "rocks", "flower", "plants", "foliage", "tree1", "hqlush"]),
        ("livingship", ["livingship"]),
        ("nevada", ["nevada", "grass", "rocks", "flower", "plants", "foliage", "tree1"]),
        ("rainforest", ["rainforest", "grass", "rocks", "flower", "plants", "foliage", "tree1"]),
        ("hugelush", ["hugelush", "hugering", "grass", "rocks", "flower", "plants", "hqlush"]),
        ("hugering", ["hugering", "grass", "rocks", "flower", "plants", "hqlush"]),
        ("hugerock", ["hugerock", "grass", "rocks", "flower", "plants", "hqlush"]),
        ("hugescorched", ["hugescorched", "grass", "rocks", "flower", "plants", "scorched"]),
        ("hugetoxic", ["hugetoxic", "grass", "rocks", "plants", "toxic"]),
        ("hugewplant", ["hugewplant", "grass", "rocks", "plants", "radioactive"]),
        ("burnt", ["burnt", "noxious", "hqlush"]),
        ("desolate", ["desolate", "noxious", "rocky"]),
        ("floral", ["floral", "rocks", "hqlush", "grass", "flower", "plants", "foliage"]),
        ("irradiated", ["irradiated", "noxious", "radioactive"]),
        ("noxious", ["noxious", "rocky", "toxic"]),
        ("rocky", ["rocky", "rocks", "swamp", "hqlush", "grass", "flower", "plants", "foliage", "tree1"]),
        ("ruins", ["ruins", "rocks", "hqlush", "grass", "flower", "plants", "foliage", "tree1"]),
        ("subzero", ["subzero", "frozen", "noxious"]),
        ("tree1", ["grass", "rocks", "flower", "plants", "foliage", "tree1"]),
        ("hqlush", ["hqlush", "grass", "rocks", "flower", "plants", "foliage"]),
        ("lushroom", ["lushroom", "hqlush", "grass", "rocks", "flower", "plants", "foliage"]),
        ("rocks", ["hqlush", "grass", "flower", "plants", "foliage", "tree1"]),
        ("snow", ["frozen", "subzero"]),
        ("underwater", ["underwater"]),
        ("beamstone", ["beamstone", "rocks", "grass", "flower", "plants", "foliage"]),
        ("bonespire", ["bonespire", "rocks", "grass", "flower", "plants", "foliage"]),
        ("contour", ["contour", "rocks", "grass", "flower", "plants", "foliage"]),
        ("elbubble", ["elbubble", "rocks", "grass", "flower", "plants", "foliage"]),
        ("fractalcube", ["fractalcube", "rocks", "grass", "flower", "plants", "foliage"]),
        ("hexagon", ["hexagon", "rocks", "grass", "flower", "plants", "foliage"]),
        ("houdiniprops", ["houdiniprops", "weird", "rocks", "grass", "flower", "plants", "foliage"]),
        ("hydrogarden", ["hydrogarden", "rocks", "grass", "flower", "plants", "foliage"]),
        ("irrishells", ["irrishells", "rocks", "grass", "flower", "plants", "foliage"]),
        ("mstructures", ["mstructures", "rocks", "grass", "flower", "plants", "foliage"]),
        ("shards", ["shards", "rocks", "grass", "flower", "plants", "foliage"]),
        ("wirecells", ["wirecells", "rocks", "grass", "flower", "plants", "foliage"]),
        ("burntremix", ["burntremix", "burnt"]),
        ("gasgiants", ["gasgiants", "gas"]),
        ("irradremix", ["irradremix", "irradiated"]),
        ("jungle", ["jungle", "hqlush", "grass", "flower", "plants", "foliage"]),
        ("noxremix", ["noxremix", "noxious"]),
        ("ocean", ["ocean"]),
        ("subzremix", ["subzremix", "subzero"]),
        ("deepwater", ["deepwater"]),
        ("waterworld", ["waterworld", "grass", "rocks", "weird"]),
    ];

    // a lush tree is a "tree" that isn't one of these biomes' trees
    private static readonly string[] NotLush =
    [
        "barren", "dead", "toxic", "underwater", "weird", "frozen", "radioactive", "scorched", "lava", "cave", "hugering",
        "burnt", "desolate", "floral", "irradiated", "noxious", "rocky", "ruins", "subzero",
    ];

    /// <summary>the theme words of a model (may contain the same word more than once).</summary>
    public static IReadOnlyList<string> Of(string modelPath)
    {
        string model = modelPath.ToLowerInvariant();
        var words = new List<string>();
        foreach ((string keyword, string[] themeWords) in Themes)
        {
            if (model.Contains(keyword, StringComparison.Ordinal))
            {
                words.AddRange(themeWords);
            }
        }
        // operator precedence restricts the buildable-parts exclusion to the wreck match.
        if (model.Contains("building", StringComparison.Ordinal) || model.Contains("flag", StringComparison.Ordinal) ||
            model.Contains("construct", StringComparison.Ordinal) ||
            (model.Contains("wreck", StringComparison.Ordinal) && !model.Contains("buildableparts", StringComparison.Ordinal)))
        {
            words.AddRange(["industrial", "rocks"]);
        }
        else if (model.Contains("tree", StringComparison.Ordinal) && !NotLush.Any(word => model.Contains(word, StringComparison.Ordinal)))
        {
            words.Add("lush");
        }
        return words;
    }
}
