using Plumgen.Core.Biomes;

namespace Plumgen.Core.GameData;

/// <summary>
/// default placements and per-category model lists used when the active template does not supply them.
/// </summary>
public static partial class StandardLists
{
    private static readonly Dictionary<string, PlacementSettings> SettingsByPlacement;

    // partial class field order is unspecified. use the static constructor so the data tables are initialized before
    // lookup construction.
    static StandardLists()
    {
        SettingsByPlacement = SpawnDensities.ToDictionary(settings => settings.Name);
    }

    /// <summary>the standard placements, e.g. "floraclump".</summary>
    public static IReadOnlyList<string> Placements => PlacementNames;

    /// <summary>
    /// returns models for <paramref name="category"/>. repeated entries increase the selection probability during
    /// generation.
    /// </summary>
    public static IReadOnlyList<string> ModelsFor(PropCategory category) => category switch
    {
        PropCategory.DistantObjects => DistantObjectModels,
        PropCategory.Landmarks => LandmarkModels,
        PropCategory.Objects => ObjectModels,
        PropCategory.DetailObjects => DetailObjectModels,
        _ => throw new ArgumentOutOfRangeException(nameof(category), category, null),
    };

    /// <summary>
    /// returns spawn settings for <paramref name="placement"/> or null for unknown patterns such as <c>FORESTX</c>,
    /// which spawn no props.
    /// </summary>
    public static PlacementSettings? SettingsOf(string placement) => SettingsByPlacement.GetValueOrDefault(placement);
}
