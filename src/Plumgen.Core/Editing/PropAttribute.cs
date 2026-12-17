using System.Globalization;
using Plumgen.Core.Biomes;

namespace Plumgen.Core.Editing;

/// <summary>determines how the editor reads and displays an attribute.</summary>
public enum AttributeKind
{
    /// <summary>"instanced" or "single".</summary>
    PropType,

    /// <summary>chosen from a list, not typed (the model and the placement).</summary>
    ChosenFromList,

    /// <summary>a whole number, e.g. 0, 45 or -128.</summary>
    WholeNumber,

    /// <summary>any number, e.g. 1 or 0.25.</summary>
    Number,

    /// <summary>true or false.</summary>
    YesNo,

    /// <summary>shown, but can't be changed.</summary>
    ReadOnly,
}

/// <summary>
/// describes how the editor displays, validates and updates a prop attribute. <see cref="All"/> defines display
/// order.
/// </summary>
public sealed class PropAttribute
{
    private readonly Func<Prop, string> _valueText;
    private readonly Func<Prop, double, Prop>? _setNumber;
    private readonly Func<Prop, bool, Prop>? _setYesNo;

    private PropAttribute(string name, AttributeKind kind, string description, Func<Prop, string> valueText,
        Func<Prop, double, Prop>? setNumber = null, Func<Prop, bool, Prop>? setYesNo = null)
    {
        Name = name;
        Kind = kind;
        Description = description;
        _valueText = valueText;
        _setNumber = setNumber;
        _setYesNo = setYesNo;
    }

    /// <summary>attribute name used by the game.</summary>
    public string Name { get; }

    public AttributeKind Kind { get; }

    /// <summary>help text for the selected attribute.</summary>
    public string Description { get; }

    /// <summary>whether this attribute accepts typed input.</summary>
    public bool IsTyped => Kind is AttributeKind.PropType or AttributeKind.WholeNumber or AttributeKind.Number or AttributeKind.YesNo;

    /// <summary>input hint shown before editing.</summary>
    public string KindHint => Kind switch
    {
        AttributeKind.PropType => "Instanced or Single",
        AttributeKind.ChosenFromList => "pick from list",
        AttributeKind.WholeNumber => "whole number",
        AttributeKind.Number => "number",
        AttributeKind.YesNo => "TRUE or FALSE",
        _ => "read-only",
    };

    /// <summary>the prop's value of this attribute, as shown: e.g. "0.5", "true", "instanced".</summary>
    public string ValueText(Prop prop) => _valueText(prop);

    /// <summary>
    /// parses <paramref name="typed"/> and returns a modified prop if the value satisfies the attribute's
    /// constraints.
    /// </summary>
    public AttributeEdit Apply(Prop prop, string typed)
    {
        if (!IsTyped)
        {
            return AttributeEdit.Failed($"{Name} can't be edited in the value box. Filename and Placement are chosen from their lists; DrawDistance and TotalCountInTemplate are read-only.");
        }
        if (!TypedValue.TryRead(typed, out TypedValue value, out string? error))
        {
            return AttributeEdit.Failed(error);
        }

        return Kind switch
        {
            AttributeKind.PropType => TryReadPropType(value.Text, out PropType type)
                ? AttributeEdit.Done(prop with { Type = type }, type.ToString())
                : AttributeEdit.Failed($"Type must be 'Instanced' or 'Single' (you entered '{typed}')."),
            AttributeKind.WholeNumber => value.IsWholeNumber
                ? AttributeEdit.Done(_setNumber!(prop, value.Number), value.PythonText)
                : AttributeEdit.Failed($"{Name} must be a whole number, e.g. 0, 45 or -128 (you entered '{typed}')."),
            AttributeKind.Number => value.IsNumber
                ? AttributeEdit.Done(_setNumber!(prop, value.Number), value.PythonText)
                : AttributeEdit.Failed($"{Name} must be a number, e.g. 1 or 0.25 (you entered '{typed}')."),
            _ => value.Text.ToUpperInvariant() switch
            {
                "TRUE" => AttributeEdit.Done(_setYesNo!(prop, true), "TRUE"),
                "FALSE" => AttributeEdit.Done(_setYesNo!(prop, false), "FALSE"),
                _ => AttributeEdit.Failed($"{Name} must be TRUE or FALSE (you entered '{typed}'). Tip: the \u25b2/\u25bc buttons switch between them."),
            },
        };
    }

    /// <summary>attributes in editor display order.</summary>
    public static IReadOnlyList<PropAttribute> All { get; } =
    [
        TypeAttribute("Type: 'Instanced' or 'Single'.\n\nInstanced = copies are drawn together (better performance, used by most props).\nSingle = each copy is drawn on its own: very long draw distance and doesn't vanish on slopes, but heavy, and can crash the game if overused."),
        ChosenFromList("Filename", p => p.ModelPath, "Filename: the 3D model this prop spawns.\n\nTo change it, pick a model in the Models list and click 'Use Selected Model' (or double-click it)."),
        ChosenFromList("Placement", p => p.Placement, "Placement: a named spawn pattern that controls how copies of the prop are spaced and grouped. Click one in the Placement list to read its settings, then 'Use Selected Placement'.\n\nTip: give each prop in a biome a different placement, coverage or density so props don't overlap. Names containing 'X' may be switched off and never spawn."),
        WholeNumber("MinHeight", p => p.MinHeight, (p, value) => p with { MinHeight = value }, "MinHeight: lowest height, relative to sea level, the prop can spawn at.\n\nFor props in 'Underwater' tile types, set this to -128 or they won't spawn."),
        WholeNumber("MaxHeight", p => p.MaxHeight, (p, value) => p with { MaxHeight = value }, "MaxHeight: highest height, relative to sea level, the prop can spawn at."),
        WholeNumber("MinAngle", p => p.MinAngle, (p, value) => p with { MinAngle = value }, "MinAngle: minimum terrain slope (degrees) the prop can spawn on.\n\nA wider MinAngle-MaxAngle range spawns more props (lower performance). 180 = every angle."),
        WholeNumber("MaxAngle", p => p.MaxAngle, (p, value) => p with { MaxAngle = value }, "MaxAngle: maximum terrain slope (degrees) the prop can spawn on.\n\nA wider MinAngle-MaxAngle range spawns more props (lower performance). 180 = every angle."),
        Number("MinScale", p => p.MinScale, (p, value) => p with { MinScale = value }, "MinScale: smallest size a copy of the prop can spawn at (1 = original size).\n\nA big gap between MinScale and MaxScale = very varied sizes."),
        Number("MaxScale", p => p.MaxScale, (p, value) => p with { MaxScale = value }, "MaxScale: largest size a copy of the prop can spawn at (1 = original size).\n\nA big gap between MinScale and MaxScale = very varied sizes."),
        Number("MinScaleY", p => p.MinScaleY, (p, value) => p with { MinScaleY = value }, "MinScaleY: smallest extra vertical stretch. Mostly used for detail objects like grass; it distorts large props."),
        Number("MaxScaleY", p => p.MaxScaleY, (p, value) => p with { MaxScaleY = value }, "MaxScaleY: largest extra vertical stretch. Mostly used for detail objects like grass; it distorts large props."),
        Number("PatchEdgeScaling", p => p.PatchEdgeScaling, (p, value) => p with { PatchEdgeScaling = value }, "PatchEdgeScaling: shrinks props at the edges of a patch, for a smooth transition (e.g. from grass to dirt or beach). Meant for dense detail objects.\n\nNot recommended for large or sparse props (sizes become erratic); use MinScale/MaxScale for those."),
        WholeNumber("MaxXZRotation", p => p.MaxXZRotation, (p, value) => p with { MaxXZRotation = value }, "MaxXZRotation: maximum random tilt (rotation around the X and Z axes). 0 = always upright."),
        WholeNumber("MaxYRotation", p => p.MaxYRotation, (p, value) => p with { MaxYRotation = value }, "MaxYRotation: added in the Worlds Part 1 update. Most likely the maximum random turn around the vertical (Y) axis; vanilla props usually use 360 (any direction)."),
        WholeNumber("MaxRaise", p => p.MaxRaise, (p, value) => p with { MaxRaise = value }, "MaxRaise: added in the Worlds Part 1 update; its exact effect isn't documented yet. Vanilla props usually use 0."),
        WholeNumber("MaxLower", p => p.MaxLower, (p, value) => p with { MaxLower = value }, "MaxLower: added in the Worlds Part 1 update; its exact effect isn't documented yet. Vanilla props usually use 0."),
        YesNo("DestroyedByPlayerShip", p => p.DestroyedByPlayerShip, (p, value) => p with { DestroyedByPlayerShip = value }, "DestroyedByPlayerShip: TRUE = the player's ship destroys this prop on contact.\n\nCaution: huge props set to FALSE can trap a player's ship on the planet."),
        YesNo("DestroyedByTerrainEdit", p => p.DestroyedByTerrainEdit, (p, value) => p with { DestroyedByTerrainEdit = value }, "DestroyedByTerrainEdit: TRUE = the Terrain Manipulator can destroy this prop."),
        YesNo("IsFloatingIsland", p => p.IsFloatingIsland, (p, value) => p with { IsFloatingIsland = value }, "IsFloatingIsland: added in the Worlds Part 1 update; its exact effect isn't documented yet. TRUE or FALSE (vanilla props are usually FALSE)."),
        YesNo("CreaturesCanEat", p => p.CreaturesCanEat, (p, value) => p with { CreaturesCanEat = value }, "CreaturesCanEat: TRUE = creatures can eat this prop.  /\u1420\u239a-\u239a\u30de"),
        Number("Coverage", p => p.Coverage, (p, value) => p with { Coverage = value }, "Coverage: affects how copies are spaced and grouped (as far as we know, not the total number). Changing Placement is usually more effective.\n\nSet to 0 to hide a prop without deleting it. Caution: very high coverage (e.g. 1) can crash the game."),
        Number("FlatDensity", p => p.FlatDensity, (p, value) => p with { FlatDensity = value }, "FlatDensity: how densely the prop spawns on flat ground. Useful for dense forests.\n\nCaution: high density together with a tightly grouped Placement can crash the game."),
        Number("SlopeDensity", p => p.SlopeDensity, (p, value) => p with { SlopeDensity = value }, "SlopeDensity: how densely the prop spawns on slopes.\n\nHuge props on slopes may 'despawn' as you approach. Caution: high density together with a tightly grouped Placement can crash the game."),
        Number("SlopeMultiplier", p => p.SlopeMultiplier, (p, value) => p with { SlopeMultiplier = value }, "SlopeMultiplier: multiplies the density on sloped terrain."),
        ReadOnly("DrawDistance", p => p.TemplateCategory.ToString(), "DrawDistance (read-only): the category this prop had in the biome template (csv), which may differ from where it is now.\n\nThe game decides draw distance by category, so some props may not spawn if moved to a different category than in vanilla."),
        ReadOnly("TotalCountInTemplate", p => p.Suggestions.Count.ToString(CultureInfo.InvariantCulture), "TotalCountInTemplate (read-only): how many props in the selected biome template (csv) use this model. They fill the 'Suggested Props' list.\n\nAfter switching templates, use Tools > Refresh Suggested Props."),
    ];

    // match the two supported names explicitly. the standard enum parser also accepts numeric values.
    private static bool TryReadPropType(string text, out PropType type)
    {
        foreach (PropType candidate in Enum.GetValues<PropType>())
        {
            if (candidate.ToString().Equals(text, StringComparison.OrdinalIgnoreCase))
            {
                type = candidate;
                return true;
            }
        }
        type = default;
        return false;
    }

    private static string FormatNumber(double value) => value.ToString("R", CultureInfo.InvariantCulture);

    private static PropAttribute TypeAttribute(string description) =>
        new("Type", AttributeKind.PropType, description, p => p.Type.ToString());

    private static PropAttribute ChosenFromList(string name, Func<Prop, string> value, string description) =>
        new(name, AttributeKind.ChosenFromList, description, value);

    private static PropAttribute WholeNumber(string name, Func<Prop, double> get, Func<Prop, double, Prop> set, string description) =>
        new(name, AttributeKind.WholeNumber, description, p => FormatNumber(get(p)), setNumber: set);

    private static PropAttribute Number(string name, Func<Prop, double> get, Func<Prop, double, Prop> set, string description) =>
        new(name, AttributeKind.Number, description, p => FormatNumber(get(p)), setNumber: set);

    private static PropAttribute YesNo(string name, Func<Prop, bool> get, Func<Prop, bool, Prop> set, string description) =>
        new(name, AttributeKind.YesNo, description, p => get(p) ? "TRUE" : "FALSE", setYesNo: set);

    private static PropAttribute ReadOnly(string name, Func<Prop, string> value, string description) =>
        new(name, AttributeKind.ReadOnly, description, value);
}

/// <summary>updated prop or validation error.</summary>
/// <param name="BoxText">display value from <see cref="TypedValue.PythonText"/> after an edit.</param>
public sealed record AttributeEdit(Prop? Changed, string? Error, string? BoxText)
{
    public static AttributeEdit Done(Prop changed, string boxText) => new(changed, null, boxText);

    public static AttributeEdit Failed(string error) => new(null, error, null);
}
