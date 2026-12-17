using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Plumgen.Core.Common;
using Plumgen.GameFiles.Import;

namespace Plumgen.GameFiles.Templates;

/// <summary>
/// writes one csv row per prop, including duplicates. follow <see cref="BiomeFolderImport.ListFiles"/> order so
/// repeated runs produce consistent output.
/// </summary>
public static partial class BiomeTemplateMaker
{
    /// <summary>column order for compatibility with plumgen 1 templates.</summary>
    public static readonly IReadOnlyList<string> Columns =
    [
        "Type", "Filename", "Placement", "MinHeight", "MaxHeight", "MinAngle", "MaxAngle", "MinScale", "MaxScale",
        "MinScaleY", "MaxScaleY", "PatchEdgeScaling", "MaxXZRotation", "MaxYRotation", "MaxRaise", "MaxLower",
        "DestroyedByPlayerShip", "DestroyedByTerrainEdit", "IsFloatingIsland", "CreaturesCanEat", "Coverage",
        "FlatDensity", "SlopeDensity", "SlopeMultiplier", "DrawDistance",
    ];

    // read spawn attributes from the prop and derive draw distance from its category.
    private static readonly string[] Settings = [.. Columns.Take(Columns.Count - 1)];

    // files before next (2018) had longer names for most settings: each column's name in those files
    private static readonly (string Column, string OldName)[] BeforeNextNames =
    [
        ("Type", "Type"), ("Filename", "Filename"), ("Placement", "Placement"),
        ("MinHeight", "RestrictionsMinHeight"), ("MaxHeight", "RestrictionsMaxHeight"),
        ("MinAngle", "RestrictionsMinAngle"), ("MaxAngle", "RestrictionsMaxAngle"),
        ("MinScale", "PositioningMinScale"), ("MaxScale", "PositioningMaxScale"),
        ("MinScaleY", "PositioningMinScaleY"), ("MaxScaleY", "PositioningMaxScaleY"),
        ("PatchEdgeScaling", "PositioningPatchEdgeScaling"), ("MaxXZRotation", "PositioningMaxXZRotation"),
        ("DestroyedByPlayerShip", "DestroyedByPlayerVehicle"), ("CreaturesCanEat", "ObjectCreaturesCanEat"),
        ("Coverage", "PlacementCoverage"), ("FlatDensity", "PlacementFlatDensity"),
        ("SlopeDensity", "PlacementSlopeDensity"), ("SlopeMultiplier", "PlacementSlopeMultiplier"),
    ];

    private static readonly string[] Lists = ["DistantObjects", "Landmarks", "Objects", "DetailObjects"];

    /// <summary>
    /// validates the filename stem for an unsorted template. allow only letters, digits and underscores.
    /// </summary>
    public static bool IsValidName(string name) => ValidName().IsMatch(name);

    /// <summary>appends the unsorted csv suffix to the template name.</summary>
    public static string FileName(string name) => $"{name}-unsorted.csv";

    /// <summary>
    /// writes a csv template from the selected biome files, replacing an existing file at
    /// <paramref name="csvFile"/>.
    /// </summary>
    /// <param name="progress">told about every file read.</param>
    /// <exception cref="FormatException">a biome file isn't valid xml.</exception>
    public static int Make(string importFolder, ImportGameVersion version, string csvFile,
        IProgress<WorkProgress>? progress = null, CancellationToken cancellation = default)
    {
        List<string> files = BiomeFolderImport.ListFiles(importFolder)
            .Where(file => StagedObjects.IsPacked(file) || file.EndsWith(".exml", StringComparison.OrdinalIgnoreCase) || file.EndsWith(".mxml", StringComparison.OrdinalIgnoreCase))
            .ToList();
        var csv = new StringBuilder();
        AppendRow(csv, Columns);
        int props = 0;
        for (int i = 0; i < files.Count; i++)
        {
            cancellation.ThrowIfCancellationRequested();
            progress?.Report(new WorkProgress(i + 1, files.Count, $"Reading {Path.GetFileName(StagedObjects.DisplayPath(files[i]))}"));
            foreach (IReadOnlyList<string> row in Rows(files[i], version))
            {
                AppendRow(csv, row);
                props++;
            }
        }
        // written at the end, in one go: a failed run doesn't leave half a template
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(csvFile))!);
        File.WriteAllText(csvFile, csv.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        return props;
    }

    // each prop of the file, as a row of the template
    private static IEnumerable<IReadOnlyList<string>> Rows(string file, ImportGameVersion version)
    {
        string? text = StagedObjects.IsPacked(file) ? null : File.ReadAllText(file);
        if (text is not null && !text.Contains("GcObjectSpawnData", StringComparison.Ordinal))
        {
            return []; // no props: e.g. a colour palette. not even parsed, which saves time
        }
        XElement root;
        try
        {
            root = (text is null ? StagedObjects.Read(file) : GameXml.Parse(text)).Root!;
        }
        catch (System.Xml.XmlException e)
        {
            throw new FormatException($"{Path.GetFileName(StagedObjects.DisplayPath(file))} isn't valid XML: {e.Message}", e);
        }

        var rows = new List<IReadOnlyList<string>>();
        foreach (string list in Lists)
        {
            if (FindList(root, list) is not { } section)
            {
                continue;
            }
            foreach (XElement prop in SpawnData(section, version))
            {
                rows.Add(version == ImportGameVersion.BeforeNext ? BeforeNextRow(prop, list) : Row(prop, list, version == ImportGameVersion.WorldsPart2OrLater));
            }
        }
        return rows;
    }

    // the list's <property>: the first one with its name ("objects": the first without a value, as "objects" is also
    // a value's name elsewhere)
    private static XElement? FindList(XElement root, string list) =>
        root.Descendants("Property").FirstOrDefault(p => GameXml.Name(p) == list && (list != "Objects" || p.Attribute("value") is null));

    // read legacy spawn entries first, including nested entries in pre-next files.
    private static IEnumerable<XElement> SpawnData(XElement section, ImportGameVersion version)
    {
        IEnumerable<XElement> all = section.Descendants("Property");
        IEnumerable<XElement> xml = all.Where(p => GameXml.Value(p) == "GcObjectSpawnData.xml");
        return version == ImportGameVersion.BeforeNext ? xml : xml.Concat(all.Where(p => GameXml.Value(p) == "GcObjectSpawnData"));
    }

    // next and later: each setting's value, numbers in their shortest form ("1.0" -> "1")
    private static string[] Row(XElement prop, string list, bool worldsPart2)
    {
        var row = new string[Columns.Count];
        for (int i = 0; i < Settings.Length; i++)
        {
            string setting = Settings[i];
            // some mods include a trailing space in the minimum scale field.
            List<XElement> found = Named(prop, setting);
            if (found.Count == 0)
            {
                found = Named(prop, setting + " ");
            }
            if (found.Count == 0)
            {
                found = Named(prop, " " + setting);
            }
            if (found.Count == 0)
            {
                found = Named(prop, " " + setting + " ");
            }

            if (found.Count > 0)
            {
                // use the medium detail value for repeated settings. its position varies by game version and prop
                // category.
                int use = list == "DetailObjects" && found.Count > 2 ? 1
                    : found.Count > 1 ? (worldsPart2 ? 0 : 1)
                    : 0;
                row[i] = ShortNumber(GameXml.Value(found[use]) ?? "");
            }
            else
            {
                // missing in worlds part 1 files: the game's defaults
                row[i] = setting switch
                {
                    "MaxYRotation" => "180",
                    "MaxRaise" or "MaxLower" => "0",
                    "IsFloatingIsland" => "FALSE",
                    _ => "",
                };
            }
        }
        row[^1] = list;
        return row;
    }

    // before next: the old names, values as they are, and the settings those files didn't have get the game's defaults
    private static string[] BeforeNextRow(XElement prop, string list)
    {
        var row = new string[Columns.Count];
        Array.Fill(row, "");
        foreach ((string column, string oldName) in BeforeNextNames)
        {
            List<XElement> found = Named(prop, oldName);
            if (found.Count > 0)
            {
                int use = list == "DetailObjects" && found.Count > 2 ? 2 : found.Count > 1 ? 1 : 0;
                row[Index(column)] = GameXml.Value(found[use]) ?? "";
            }
        }
        row[Index("MaxYRotation")] = "180";
        row[Index("MaxRaise")] = "0";
        row[Index("MaxLower")] = "0";
        row[Index("IsFloatingIsland")] = "FALSE";
        row[Index("DestroyedByTerrainEdit")] = "TRUE";
        row[^1] = list;
        return row;

        static int Index(string column) => ((IList<string>)Columns).IndexOf(column);
    }

    private static List<XElement> Named(XElement prop, string name) => GameXml.DescendantsNamed(prop, name).ToList();

    /// <summary>write numbers in their shortest form, omitting the fractional part for whole values.</summary>
    public static string ShortNumber(string value)
    {
        if (!TryParsePythonFloat(value, out double number))
        {
            return value;
        }
        if (double.IsFinite(number) && number == Math.Floor(number))
        {
            // preserve the full integer value even for large inputs.
            return number == 0 ? "0" : new BigInteger(number).ToString(CultureInfo.InvariantCulture);
        }
        return double.IsNaN(number) ? "nan" : double.IsInfinity(number) ? (number > 0 ? "inf" : "-inf") : PythonText.Repr(number);
    }

    // accept the same numeric formats as python, including digit separators and surrounding whitespace.
    private static bool TryParsePythonFloat(string text, out double number)
    {
        number = 0;
        string trimmed = text.Trim();
        Match match = PythonFloat().Match(trimmed);
        if (!match.Success)
        {
            return false;
        }
        if (match.Groups["special"].Success)
        {
            bool negative = trimmed.StartsWith('-');
            number = match.Groups["special"].Value.StartsWith("n", StringComparison.OrdinalIgnoreCase) ? double.NaN
                : negative ? double.NegativeInfinity : double.PositiveInfinity;
            return true;
        }
        return double.TryParse(trimmed.Replace("_", "", StringComparison.Ordinal), NumberStyles.Float, CultureInfo.InvariantCulture, out number);
    }

    // quote fields containing commas, quotes or line breaks and terminate rows with crlf.
    private static void AppendRow(StringBuilder csv, IReadOnlyList<string> values)
    {
        for (int i = 0; i < values.Count; i++)
        {
            if (i > 0)
            {
                csv.Append(',');
            }
            string value = values[i];
            if (value.AsSpan().IndexOfAny(",\"\r\n") >= 0)
            {
                csv.Append('"').Append(value.Replace("\"", "\"\"", StringComparison.Ordinal)).Append('"');
            }
            else
            {
                csv.Append(value);
            }
        }
        csv.Append("\r\n");
    }

    [GeneratedRegex("^[a-zA-Z0-9_]+$")]
    private static partial Regex ValidName();

    // digits may have one _ between them
    [GeneratedRegex(@"^[+-]?(?:(?<special>inf|infinity|nan)|(?:\d(?:_?\d)*(?:\.(?:\d(?:_?\d)*)?)?|\.\d(?:_?\d)*)(?:[eE][+-]?\d(?:_?\d)*)?)$", RegexOptions.IgnoreCase)]
    private static partial Regex PythonFloat();
}
