using System.Xml.Linq;
using Plumgen.Core.Planets;

namespace Plumgen.GameFiles.Import;

/// <summary>reads weighted tile rows shared by individual sub-biomes and the universal tile list.</summary>
internal static class TileTypesXml
{
    /// <summary>reads rows in file order. number repeated tile types to distinguish them in the editor.</summary>
    public static List<TileTypeRow> ReadRows(XContainer document, string listName)
    {
        var rows = new List<TileTypeRow>();
        foreach (XElement list in GameXml.DescendantsNamed(document, listName))
        {
            foreach (XElement option in GameXml.ChildrenOfType(list, "GcExternalObjectListOptions"))
            {
                rows.Add(ReadRow(option, rows));
            }
        }
        return rows;
    }

    private static TileTypeRow ReadRow(XElement option, List<TileTypeRow> earlierRows)
    {
        string probability = GameXml.Value(GameXml.Child(option, "Probability")
            ?? throw new FormatException("A tile type has no 'Probability'.")) ?? "";
        XElement? tileTypeElement = GameXml.Child(option, "TileType") is { } tileType ? GameXml.Child(tileType, "TileType") : null;
        string tileTypeName = (tileTypeElement is null ? null : GameXml.Value(tileTypeElement))
            ?? throw new FormatException("A tile type has no 'TileType'.");

        var row = new TileTypeRow(UniqueName(tileTypeName, earlierRows), NumberText.Parse(probability));
        row.ObjectFiles.AddRange(ReadObjectFiles(option));
        return row;
    }

    // compare against earlier rows in order to preserve legacy numbering.
    private static string UniqueName(string tileType, List<TileTypeRow> earlierRows)
    {
        string name = tileType;
        int count = 2;
        foreach (TileTypeRow row in earlierRows)
        {
            if (row.Name == name)
            {
                name = $"{tileType}{count}";
                count++;
            }
        }
        return name;
    }

    private static List<string> ReadObjectFiles(XElement option)
    {
        // current files: <Property name="Options"> <Property value="METADATA/.../FULL.MBIN" /> ...
        var files = new List<string>();
        bool olderFormat = false;
        foreach (XElement options in GameXml.DescendantsNamed(option, "Options"))
        {
            foreach (XElement file in GameXml.Children(options))
            {
                string? value = GameXml.Value(file);
                if (value is "VariableSizeString.xml" or "NMSString0x80.xml")
                {
                    olderFormat = true;
                    break;
                }
                files.Add(value ?? "");
            }
            if (olderFormat)
            {
                break;
            }
        }

        // next to worlds part 1: <Property value="VariableSizeString.xml"> <Property name="Value" value="..."/>
        if (olderFormat)
        {
            IEnumerable<XElement> strings = GameXml.Descendants(option).Where(p => GameXml.Value(p) == "NMSString0x80.xml")
                .Concat(GameXml.Descendants(option).Where(p => GameXml.Value(p) == "VariableSizeString.xml"));
            files.AddRange(strings.Select(s => GameXml.Value(GameXml.Child(s, "Value")
                ?? throw new FormatException("A tile type's file name has no 'Value'.")) ?? ""));
        }
        return files;
    }
}
