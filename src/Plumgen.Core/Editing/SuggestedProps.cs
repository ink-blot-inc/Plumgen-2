using Plumgen.Core.Biomes;

namespace Plumgen.Core.Editing;

/// <summary>finds template entries that use the same model and applies their settings to the selected prop.</summary>
public static class SuggestedProps
{
    /// <summary>
    /// refreshes suggestions across <paramref name="biomes"/> using <paramref name="template"/>. returns the
    /// number of props with at least one match.
    /// </summary>
    public static int Refresh(IEnumerable<Biome> biomes, BiomeTemplate template)
    {
        int withSuggestions = 0;
        foreach (Biome biome in biomes)
        {
            foreach (PropCategory category in Enum.GetValues<PropCategory>())
            {
                List<Prop> props = biome.PropsIn(category);
                for (int i = 0; i < props.Count; i++)
                {
                    props[i] = props[i] with { Suggestions = template.PropsUsingModel(props[i].ModelPath) };
                    withSuggestions += props[i].Suggestions.Count > 0 ? 1 : 0;
                }
            }
        }
        return withSuggestions;
    }

    /// <summary>
    /// copies the model, placement and settings from <paramref name="suggestion"/> while preserving the existing
    /// alternatives.
    /// </summary>
    public static Prop Use(Prop prop, Prop suggestion) => suggestion with { Suggestions = prop.Suggestions };

    /// <summary>true when <paramref name="prop"/> has exactly the settings of <paramref name="suggestion"/>.</summary>
    public static bool Matches(Prop prop, Prop suggestion) => Use(prop, suggestion) == prop;
}
