using Plumgen.Core.Biomes;
using Plumgen.Core.GameData;

namespace Plumgen.App.BuildBiomes;

/// <summary>provides model and placement choices from the standard lists or the active csv template.</summary>
public sealed class PickLists
{
    private readonly Func<PropCategory, IReadOnlyList<string>> _modelsFor;
    private readonly Dictionary<PropCategory, IReadOnlyList<string>> _distinctModels = [];

    private PickLists(string source, Func<PropCategory, IReadOnlyList<string>> modelsFor, IReadOnlyList<string> placements)
    {
        Source = source;
        _modelsFor = modelsFor;
        Placements = placements;
    }

    public static PickLists Standard { get; } = new("", StandardLists.ModelsFor, StandardLists.Placements);

    public static PickLists From(BiomeTemplate template) => new(template.Name, template.ModelsIn, template.Placements());

    /// <summary>source template name, or an empty string for the standard lists.</summary>
    public string Source { get; }

    public IReadOnlyList<string> Placements { get; }

    /// <summary>distinct models for <paramref name="category"/>.</summary>
    /// <remarks>always the same list object for a category, so a picker can tell when it already shows it.</remarks>
    public IReadOnlyList<string> ModelsFor(PropCategory category)
    {
        if (!_distinctModels.TryGetValue(category, out IReadOnlyList<string>? models))
        {
            models = _modelsFor(category).Distinct().ToList();
            _distinctModels[category] = models;
        }
        return models;
    }
}
