namespace Plumgen.Core.Biomes;

/// <summary>
/// each category determines draw distance. enum names must match the game's xml property names because export writes
/// them directly.
/// </summary>
public enum PropCategory
{
    /// <summary>seen from very far away: big trees, huge rocks.</summary>
    DistantObjects,

    /// <summary>large props: trees, big rocks, buildings.</summary>
    Landmarks,

    /// <summary>medium props: bushes, boulders.</summary>
    Objects,

    /// <summary>small props close to the player: grass, flowers, pebbles.</summary>
    DetailObjects,
}
