using Plumgen.Core.Biomes;
using Plumgen.Core.Common;
using Plumgen.GameFiles.Presets;

namespace Plumgen.GameFiles.Templates;

/// <summary>reads one prop per csv row. match columns by game attribute name so templates can reorder fields.</summary>
public static class BiomeTemplateFile
{
    /// <summary>the template's columns, in the order of <see cref="PropValueList"/>.</summary>
    private static readonly string[] Columns =
    [
        "Type", "Filename", "Placement", "MinHeight", "MaxHeight", "MinAngle", "MaxAngle", "MinScale", "MaxScale",
        "MinScaleY", "MaxScaleY", "PatchEdgeScaling", "MaxXZRotation", "MaxYRotation", "MaxRaise", "MaxLower",
        "DestroyedByPlayerShip", "DestroyedByTerrainEdit", "IsFloatingIsland", "CreaturesCanEat", "Coverage",
        "FlatDensity", "SlopeDensity", "SlopeMultiplier", "DrawDistance",
    ];

    public static BiomeTemplate Load(string path)
    {
        List<string[]> rows = CsvReader.ReadRows(File.ReadAllText(path));
        if (rows.Count == 0)
        {
            throw new FormatException($"The biome template (csv) {Path.GetFileName(path)} is empty.");
        }

        // where each column is: the first row has the column names
        string[] header = rows[0];
        int[] positions = Columns.Select(column => Array.IndexOf(header, column)).ToArray();
        string[] missing = Columns.Where((_, i) => positions[i] < 0).ToArray();
        if (missing.Length > 0)
        {
            throw new FormatException(
                $"The biome template (csv) {Path.GetFileName(path)} has no column {string.Join(", ", missing)}.");
        }

        var props = new List<Prop>();
        for (int rowNumber = 1; rowNumber < rows.Count; rowNumber++)
        {
            string[] row = rows[rowNumber];
            try
            {
                // normalize path separators in imported model paths.
                string[] values = positions.Select(position => row[position].Replace('\\', '/')).ToArray();
                props.Add(PropValueList.ToProp(values, ValueList<Prop>.Empty));
            }
            catch (Exception e) when (e is FormatException or ArgumentException or IndexOutOfRangeException)
            {
                throw new FormatException(
                    $"Row {rowNumber + 1} of the biome template (csv) {Path.GetFileName(path)} can't be read: {e.Message}", e);
            }
        }
        return new BiomeTemplate(Path.GetFileName(path), props);
    }
}
