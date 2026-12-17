using Plumgen.Core.Biomes;
using Plumgen.Core.Common;

namespace Plumgen.GameFiles.Presets;

/// <summary>ordered text fields for one preset prop. field positions follow the plumgen 1 preset format.</summary>
internal static class PropValueList
{
    /// <summary>values per prop, without the suggestions list that may follow them.</summary>
    public const int ValueCount = 25;

    /// <summary>pre-worlds part 1 records omit type, rotation, vertical offsets and the floating island flag.</summary>
    public const int OldValueCount = 20;

    /// <summary>
    /// inserts defaults for the five fields missing from older presets. current records pass through unchanged.
    /// </summary>
    public static List<string> UpgradeOldLayout(List<string> values)
    {
        // legacy readers treat fewer than 24 values as the old layout.
        if (values.Count >= 24)
        {
            return values;
        }
        var upgraded = new List<string>(values);
        upgraded.Insert(0, "Instanced"); // type
        upgraded.Insert(13, "180");      // maximum rotation about the vertical axis
        upgraded.Insert(14, "0");        // maximum upward offset
        upgraded.Insert(15, "0");        // maximum downward offset
        upgraded.Insert(18, "FALSE");    // floating island flag
        return upgraded;
    }

    public static Prop ToProp(IReadOnlyList<string> values, ValueList<Prop> suggestions)
    {
        if (values.Count < ValueCount)
        {
            throw new FormatException($"A prop needs {ValueCount} values, this one has {values.Count}: [{string.Join(", ", values)}]");
        }

        return new Prop
        {
            Type = Enum.Parse<PropType>(values[0], ignoreCase: true),
            ModelPath = values[1],
            Placement = values[2],
            MinHeight = Number(values, 3),
            MaxHeight = Number(values, 4),
            MinAngle = Number(values, 5),
            MaxAngle = Number(values, 6),
            MinScale = Number(values, 7),
            MaxScale = Number(values, 8),
            MinScaleY = Number(values, 9),
            MaxScaleY = Number(values, 10),
            PatchEdgeScaling = Number(values, 11),
            MaxXZRotation = Number(values, 12),
            MaxYRotation = Number(values, 13),
            MaxRaise = Number(values, 14),
            MaxLower = Number(values, 15),
            DestroyedByPlayerShip = YesNo(values, 16),
            DestroyedByTerrainEdit = YesNo(values, 17),
            IsFloatingIsland = YesNo(values, 18),
            CreaturesCanEat = YesNo(values, 19),
            Coverage = Number(values, 20),
            FlatDensity = Number(values, 21),
            SlopeDensity = Number(values, 22),
            SlopeMultiplier = Number(values, 23),
            TemplateCategory = Enum.Parse<PropCategory>(values[24], ignoreCase: true),
            Suggestions = suggestions,
        };
    }

    public static string[] ToValues(Prop prop) =>
    [
        prop.Type.ToString(),
        prop.ModelPath,
        prop.Placement,
        NumberText.Format(prop.MinHeight),
        NumberText.Format(prop.MaxHeight),
        NumberText.Format(prop.MinAngle),
        NumberText.Format(prop.MaxAngle),
        NumberText.Format(prop.MinScale),
        NumberText.Format(prop.MaxScale),
        NumberText.Format(prop.MinScaleY),
        NumberText.Format(prop.MaxScaleY),
        NumberText.Format(prop.PatchEdgeScaling),
        NumberText.Format(prop.MaxXZRotation),
        NumberText.Format(prop.MaxYRotation),
        NumberText.Format(prop.MaxRaise),
        NumberText.Format(prop.MaxLower),
        YesNoText(prop.DestroyedByPlayerShip),
        YesNoText(prop.DestroyedByTerrainEdit),
        YesNoText(prop.IsFloatingIsland),
        YesNoText(prop.CreaturesCanEat),
        NumberText.Format(prop.Coverage),
        NumberText.Format(prop.FlatDensity),
        NumberText.Format(prop.SlopeDensity),
        NumberText.Format(prop.SlopeMultiplier),
        prop.TemplateCategory.ToString(),
    ];

    private static double Number(IReadOnlyList<string> values, int index) =>
        NumberText.TryParse(values[index], out double number)
            ? number
            : throw new FormatException($"Value {index} of a prop should be a number, but is '{values[index]}'.");

    // interpret empty booleans as true for compatibility with older preset suggestions.
    private static bool YesNo(IReadOnlyList<string> values, int index) => values[index].ToUpperInvariant() switch
    {
        "TRUE" or "" => true,
        "FALSE" => false,
        _ => throw new FormatException($"Value {index} of a prop should be TRUE or FALSE, but is '{values[index]}'."),
    };

    private static string YesNoText(bool value) => value ? "TRUE" : "FALSE";
}
