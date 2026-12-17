using Plumgen.Core.Common;

namespace Plumgen.Core.Biomes;

/// <summary>
/// immutable model and spawn settings for one <c>GcObjectSpawnData</c> entry. attribute names follow the game files.
/// edits replace the record so biomes and undo snapshots can share unchanged props.
/// </summary>
public sealed record Prop
{
    public PropType Type { get; init; } = PropType.Instanced;

    /// <summary>path to the model's scene in the game archives.</summary>
    public required string ModelPath { get; init; }

    /// <summary>
    /// a named spawn pattern (e.g. "floraclump", "grass") that controls how copies are spaced and grouped.
    /// </summary>
    public required string Placement { get; init; }

    /// <summary>lowest height, relative to sea level, the prop can spawn at (-128 for underwater props).</summary>
    public double MinHeight { get; init => field = PropNumbers.Round(value); }

    /// <summary>highest height, relative to sea level, the prop can spawn at.</summary>
    public double MaxHeight { get; init => field = PropNumbers.Round(value); }

    /// <summary>minimum terrain slope (degrees) the prop can spawn on.</summary>
    public double MinAngle { get; init => field = PropNumbers.Round(value); }

    /// <summary>maximum terrain slope (degrees) the prop can spawn on.</summary>
    public double MaxAngle { get; init => field = PropNumbers.Round(value); }

    /// <summary>smallest size of a copy (1 = the model's own size).</summary>
    public double MinScale { get; init => field = PropNumbers.Round(value); }

    /// <summary>largest size of a copy (1 = the model's own size).</summary>
    public double MaxScale { get; init => field = PropNumbers.Round(value); }

    /// <summary>smallest extra vertical stretch (mostly for grass).</summary>
    public double MinScaleY { get; init => field = PropNumbers.Round(value); }

    /// <summary>largest extra vertical stretch (mostly for grass).</summary>
    public double MaxScaleY { get; init => field = PropNumbers.Round(value); }

    /// <summary>shrinks copies at the edge of a patch, for a smooth transition (for dense detail objects).</summary>
    public double PatchEdgeScaling { get; init => field = PropNumbers.Round(value); }

    /// <summary>maximum random tilt. 0 = always upright.</summary>
    public double MaxXZRotation { get; init => field = PropNumbers.Round(value); }

    /// <summary>maximum random turn around the vertical axis (vanilla props usually use 180 or 360).</summary>
    public double MaxYRotation { get; init => field = PropNumbers.Round(value); } = 180;

    /// <summary>added in the worlds part 1 update; effect not documented yet. vanilla props use 0.</summary>
    public double MaxRaise { get; init => field = PropNumbers.Round(value); }

    /// <summary>added in the worlds part 1 update; effect not documented yet. vanilla props use 0.</summary>
    public double MaxLower { get; init => field = PropNumbers.Round(value); }

    /// <summary>the player's ship destroys this prop on contact.</summary>
    public bool DestroyedByPlayerShip { get; init; } = true;

    /// <summary>the terrain manipulator can destroy this prop.</summary>
    public bool DestroyedByTerrainEdit { get; init; } = true;

    /// <summary>added in the worlds part 1 update; effect not documented yet. vanilla props use false.</summary>
    public bool IsFloatingIsland { get; init; }

    /// <summary>creatures can eat this prop.</summary>
    public bool CreaturesCanEat { get; init; } = true;

    /// <summary>
    /// affects how copies are spaced and grouped. 0 hides the prop without deleting it; very high values (e.g. 1)
    /// can crash the game.
    /// </summary>
    public double Coverage { get; init => field = PropNumbers.Round(value); }

    /// <summary>how densely the prop spawns on flat ground.</summary>
    public double FlatDensity { get; init => field = PropNumbers.Round(value); }

    /// <summary>how densely the prop spawns on slopes.</summary>
    public double SlopeDensity { get; init => field = PropNumbers.Round(value); }

    /// <summary>multiplies the density on sloped terrain.</summary>
    public double SlopeMultiplier { get; init => field = PropNumbers.Round(value); }

    /// <summary>
    /// original template category, stored as <c>DrawDistance</c>. the game uses the current category to set draw
    /// distance, so moving a model can affect its visibility.
    /// </summary>
    public PropCategory TemplateCategory { get; init; } = PropCategory.DistantObjects;

    /// <summary>template alternatives for the same model. presets store one level of suggestions.</summary>
    public ValueList<Prop> Suggestions { get; init; } = ValueList<Prop>.Empty;
}
