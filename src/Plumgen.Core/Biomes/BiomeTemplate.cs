using Plumgen.Core.Common;

namespace Plumgen.Core.Biomes;

/// <summary>ordered set of props and spawn settings loaded from a csv template.</summary>
public sealed class BiomeTemplate
{
    private readonly Dictionary<string, ValueList<Prop>> _propsByModel;

    /// <param name="name">template filename, including the csv extension.</param>
    /// <param name="props">props in file order.</param>
    public BiomeTemplate(string name, IEnumerable<Prop> props)
    {
        Name = name;
        Props = new ValueList<Prop>(props);
        _propsByModel = Props
            .GroupBy(prop => prop.ModelPath)
            .ToDictionary(group => group.Key, group => new ValueList<Prop>(group));
    }

    public string Name { get; }

    public ValueList<Prop> Props { get; }

    /// <summary>
    /// returns template props matching <paramref name="modelPath"/> in file order for the suggestions panel.
    /// </summary>
    public ValueList<Prop> PropsUsingModel(string modelPath) =>
        _propsByModel.GetValueOrDefault(modelPath, ValueList<Prop>.Empty);

    /// <summary>lists distinct models in <paramref name="category"/> in file order.</summary>
    public IReadOnlyList<string> ModelsIn(PropCategory category) =>
        Props.Where(prop => prop.TemplateCategory == category).Select(prop => prop.ModelPath).Distinct().ToList();

    /// <summary>the placements this template uses, each once, a to z.</summary>
    public IReadOnlyList<string> Placements() =>
        Props.Select(prop => prop.Placement).Where(placement => placement.Length > 0).Distinct()
            .Order(StringComparer.Ordinal).ToList();
}
