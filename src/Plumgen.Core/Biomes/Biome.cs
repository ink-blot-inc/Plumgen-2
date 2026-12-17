namespace Plumgen.Core.Biomes;

/// <summary>a biome name and the four prop lists stored in a biome objects file.</summary>
public sealed class Biome
{
    private readonly Dictionary<PropCategory, List<Prop>> _props = new()
    {
        [PropCategory.DistantObjects] = [],
        [PropCategory.Landmarks] = [],
        [PropCategory.Objects] = [],
        [PropCategory.DetailObjects] = [],
    };

    public Biome(string name)
    {
        Name = name;
    }

    /// <summary>
    /// output path relative to the mod, without a file extension, e.g. <c>Biomes/Barren/Barrenobjectsfull</c>.
    /// </summary>
    public string Name { get; set; }

    public List<Prop> DistantObjects => _props[PropCategory.DistantObjects];

    public List<Prop> Landmarks => _props[PropCategory.Landmarks];

    public List<Prop> Objects => _props[PropCategory.Objects];

    public List<Prop> DetailObjects => _props[PropCategory.DetailObjects];

    /// <summary>the list for <paramref name="category"/>, e.g. <c>biome.PropsIn(PropCategory.Landmarks)</c>.</summary>
    public List<Prop> PropsIn(PropCategory category) => _props[category];

    /// <summary>every prop, list by list, in the game's order.</summary>
    public IEnumerable<Prop> AllProps => Enum.GetValues<PropCategory>().SelectMany(PropsIn);

    /// <summary>compares biome names and the ordered contents of each prop list.</summary>
    public bool HasSameContentAs(Biome other) =>
        Name == other.Name && Enum.GetValues<PropCategory>().All(c => PropsIn(c).SequenceEqual(other.PropsIn(c)));

    /// <summary>copies the biome under <paramref name="name"/> and preserves prop order.</summary>
    /// <remarks>the props themselves can be shared: a prop never changes (an edit makes a changed copy).</remarks>
    public Biome Copy(string name)
    {
        var copy = new Biome(name);
        foreach (PropCategory category in Enum.GetValues<PropCategory>())
        {
            copy.PropsIn(category).AddRange(PropsIn(category));
        }
        return copy;
    }

    /// <summary>searches model paths for <paramref name="search"/> without regard to case.</summary>
    public bool HasModelContaining(string search) => AllProps.Any(prop => ModelContains(prop, search));

    /// <summary>true when <paramref name="prop"/>'s model path contains <paramref name="search"/> (in any case).</summary>
    public static bool ModelContains(Prop prop, string search) =>
        prop.ModelPath.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase);
}
