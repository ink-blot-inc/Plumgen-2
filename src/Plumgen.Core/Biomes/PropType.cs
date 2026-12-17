namespace Plumgen.Core.Biomes;

/// <summary>how the game draws the copies of a prop (the game's "type" attribute).</summary>
public enum PropType
{
    /// <summary>copies are drawn together: better performance. used by most props.</summary>
    Instanced,

    /// <summary>
    /// renders each instance separately at long range, including on slopes. excessive counts can crash the game.
    /// </summary>
    Single,
}
