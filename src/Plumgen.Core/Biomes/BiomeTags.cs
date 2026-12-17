namespace Plumgen.Core.Biomes;

/// <summary>
/// matches keywords in model paths to biome tags. auto-rename uses the highest-ranked tags, and auto-place uses their
/// associated planet types.
/// </summary>
public static class BiomeTags
{
    /// <summary>matches a tag to model paths and maps it to planet types.</summary>
    /// <param name="Name">short label appended by auto-rename.</param>
    /// <param name="Planets">placement keywords. an empty list defines a descriptive tag only.</param>
    /// <param name="Keywords">at least one keyword must match the model path.</param>
    /// <param name="Unless">any match excludes the model.</param>
    public sealed record Tag(string Name, string[] Planets, string[] Keywords, string[] Unless);

    // other trees are tagged by their own biome folder, not as lush
    private static readonly string[] NotLushTrees =
    [
        "barren", "dead", "toxic", "underwater", "weird", "frozen", "radioactive", "scorched", "lava", "cave",
        "hugering", "burnt", "desolate", "floral", "irradiated", "noxious", "rocky", "ruins", "subzero", "lush",
    ];

    /// <summary>rule order breaks ties between tags.</summary>
    public static IReadOnlyList<Tag> All { get; } =
    [
        new("Toxic", ["Toxic"], ["toxic"], []),
        new("Scorched", ["Scorched", "Coral"], ["scorched"], []),
        new("Radioactive", ["Radioactive"], ["radioactive"], []),
        new("Frozen", ["Frozen"], ["frozen", "snow"], []),
        new("Barren", ["Barren", "Hot"], ["barren"], []),
        new("Dead", ["Dead"], ["dead"], []),
        new("Weird", ["Weird"], ["weird"], []),
        new("Swamp", ["Swamp"], ["swamp"], []),
        new("Lava", ["Lava"], ["lava"], []),
        new("Alien", [], ["alien"], []),
        new("Alpine", ["Lush"], ["alpine"], []),
        new("Crystal", ["Crystal"], ["crystal"], []),
        new("Livingship", ["Weird"], ["livingship"], []),
        new("Nevada", ["Lush"], ["nevada"], []),
        new("Rainforest", ["Lush"], ["rainforest"], []),
        new("Huge", ["Huge", "Ruins"], ["huge"], []),
        new("Burnt", ["Burnt", "Hot"], ["burnt"], []),
        new("Desolate", ["Desolate"], ["desolate"], []),
        new("Floral", ["Floral", "Crystal"], ["floral"], []),
        new("Irradiated", ["Irradiated"], ["irradiated"], []),
        new("Noxious", ["Noxious"], ["noxious"], []),
        new("Rocky", ["Rocky", "Islands"], ["rocky"], []),
        new("Ruins", ["Ruins"], ["ruins"], []),
        new("Subzero", ["Subzero"], ["subzero"], []),
        new("BurntRemix", ["BurntRemix"], ["burntremix"], []),
        new("Gas", ["Gas", "Crystal"], ["gas"], []),
        new("IrradRemix", ["IrradRemix"], ["irradremix"], []),
        new("Jungle", ["Jungle", "Coral"], ["jungle"], []),
        new("NoxRemix", ["NoxRemix"], ["noxremix"], []),
        new("Ocean", ["Ocean"], ["ocean"], []),
        new("SubzRemix", ["SubzRemix"], ["subzremix"], []),
        new("DeepWater", [], ["deepwater"], []), // universal tile types > underwater
        new("WaterWorld", ["WaterWorld"], ["waterworld"], []),
        new("Industrial", [], ["building", "flag", "construct"], []),
        new("Industrial", [], ["wreck"], ["buildableparts"]),
        new("Lush", ["Lush"], ["lush"], []),
        new("Lush", ["Lush"], ["tree"], NotLushTrees),
    ];

    /// <summary>a biome has a tag when at least this share of its props have it.</summary>
    public const double MinShare = 0.15;

    // only these lists count: detail objects (e.g. grass) don't make a biome lush or frozen
    private static readonly PropCategory[] TaggedLists = [PropCategory.DistantObjects, PropCategory.Landmarks, PropCategory.Objects];

    private static readonly HashSet<string> Names = All.Select(tag => tag.Name).ToHashSet(StringComparer.Ordinal);

    private static readonly HashSet<string> PlanetWords =
        All.SelectMany(tag => tag.Planets).Select(word => word.ToLowerInvariant()).ToHashSet(StringComparer.Ordinal);

    // use the first matching rule to break ties.
    private static readonly Dictionary<string, int> Order = All
        .Select((tag, index) => (tag.Name, index))
        .GroupBy(pair => pair.Name)
        .ToDictionary(group => group.Key, group => group.Min(pair => pair.index));

    /// <summary>the tag names of one prop, from its model path.</summary>
    public static IReadOnlySet<string> OfProp(string modelPath)
    {
        string path = modelPath.ToLowerInvariant();
        return All.Where(tag => tag.Keywords.Any(path.Contains) && !tag.Unless.Any(path.Contains))
            .Select(tag => tag.Name).ToHashSet(StringComparer.Ordinal);
    }

    /// <summary>the biome's tag names, most common first (ties: in <see cref="All"/>'s order).</summary>
    public static IReadOnlyList<string> Of(Biome biome)
    {
        Dictionary<string, double> shares = Shares(biome);
        return shares.Where(pair => pair.Value >= MinShare - 1e-9)
            .OrderByDescending(pair => pair.Value).ThenBy(pair => Order[pair.Key])
            .Select(pair => pair.Key).ToList();
    }

    /// <summary>
    /// replaces previous tag suffixes with the top <paramref name="count"/> tags for <paramref name="biome"/>.
    /// </summary>
    public static string ShortName(Biome biome, int count = 2)
    {
        string name = biome.Name;
        int slash = name.LastIndexOf('/');
        string folder = slash >= 0 ? name[..slash] : "";
        string last = slash >= 0 ? name[(slash + 1)..] : name;
        string[] parts = last.Split('_');
        var kept = new List<string> { parts[0] };
        kept.AddRange(parts.Skip(1).Where(part => part.Length > 0 && !Names.Contains(part) && !PlanetWords.Contains(part.ToLowerInvariant())));
        foreach (string tag in Of(biome).Take(count))
        {
            if (!kept.Contains(tag))
            {
                kept.Add(tag);
            }
        }
        return (slash >= 0 ? folder + "/" : "") + string.Join('_', kept);
    }

    /// <summary>
    /// returns planet keywords from tags and the biome name. restrict name matches to known tags and planet types to
    /// avoid matching common words such as “biome”.
    /// </summary>
    public static IReadOnlySet<string> PlacementWords(Biome biome)
    {
        var tags = new HashSet<string>(Of(biome), StringComparer.Ordinal);
        var fromName = new HashSet<string>(StringComparer.Ordinal);
        foreach (string word in NameWords(biome.Name))
        {
            if (Names.Contains(word))
            {
                tags.Add(word);
            }
            else if (PlanetWords.Contains(word.ToLowerInvariant()))
            {
                fromName.Add(word.ToLowerInvariant()); // e.g. 'hot', 'coral', 'islands' from old long names
            }
        }
        var words = All.Where(tag => tags.Contains(tag.Name)).SelectMany(tag => tag.Planets).Select(word => word.ToLowerInvariant())
            .ToHashSet(StringComparer.Ordinal);
        words.UnionWith(fromName);
        return words;
    }

    /// <summary>tests whether the sub-biome filename contains any of the supplied planet keywords.</summary>
    public static bool Matches(IReadOnlySet<string> words, string subBiomeFile)
    {
        string file = subBiomeFile.ToLowerInvariant();
        return words.Any(word => word.Length > 0 && file.Contains(word, StringComparison.Ordinal));
    }

    // read suffixes from the last path segment so names from older versions can guide placement.
    private static IEnumerable<string> NameWords(string name)
    {
        string last = name.Replace('\\', '/');
        last = last[(last.LastIndexOf('/') + 1)..];
        return last.Split('_').Skip(1).Where(word => word.Length > 0);
    }

    /// <summary>
    /// restores the part of the name before the first underscore. undo preserves the full original name.
    /// </summary>
    public static string CutAtFirstUnderscore(string name) => name.Split('_')[0];

    // {tag name: share of the biome's tagged props that have it}
    private static Dictionary<string, double> Shares(Biome biome)
    {
        List<Prop> props = TaggedLists.SelectMany(biome.PropsIn).ToList();
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (Prop prop in props)
        {
            foreach (string tag in OfProp(prop.ModelPath))
            {
                counts[tag] = counts.GetValueOrDefault(tag) + 1;
            }
        }
        return props.Count == 0 ? [] : counts.ToDictionary(pair => pair.Key, pair => (double)pair.Value / props.Count);
    }
}
