using System.Text;
using System.Xml.Linq;
using Plumgen.GameFiles.Import;

namespace Plumgen.GameFiles.Export;

/// <summary>
/// matches the legacy xml writer for byte-level export comparisons. use a single-quoted declaration, utf-8 without a
/// byte order mark, compact empty tags and no trailing newline. preserve whitespace in leaf nodes, including empty
/// prop lists.
/// </summary>
public static class LxmlStyleWriter
{
    /// <summary>standard two-space indentation for biome exports.</summary>
    public const string TwoSpaces = "  ";

    /// <summary>preserves whitespace while loading an xml file.</summary>
    public static XDocument Load(string path) => GameXml.Load(path, LoadOptions.PreserveWhitespace);

    /// <summary>parses xml text without discarding whitespace.</summary>
    public static XElement Parse(string xml) => GameXml.ParseTemplate(xml);

    /// <param name="indent">indentation per level. model files use tabs and biome files use two spaces.</param>
    public static void Save(XDocument document, string path, string indent = TwoSpaces)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, ToText(document, indent), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
    }

    /// <summary>the file's text, as <see cref="Save"/> writes it.</summary>
    public static string ToText(XDocument document, string indent = TwoSpaces)
    {
        var xml = new StringBuilder();
        xml.Append("<?xml version='1.0' encoding='UTF-8'?>\n");
        // the nodes before and after the root element (e.g. mbincompiler's "file created using..." comment)
        foreach (XNode node in document.Nodes().Where(n => n is not XText))
        {
            WriteNode(xml, node, level: 0, indent);
        }
        return xml.ToString();
    }

    private static void WriteNode(StringBuilder xml, XNode node, int level, string indent)
    {
        switch (node)
        {
            case XComment comment:
                xml.Append("<!--").Append(comment.Value).Append("-->");
                break;
            case XElement element:
                WriteElement(xml, element, level, indent);
                break;
            case XText text:
                xml.Append(EscapeText(text.Value));
                break;
        }
    }

    private static void WriteElement(StringBuilder xml, XElement element, int level, string indent)
    {
        xml.Append('<').Append(element.Name.LocalName);
        foreach (XAttribute attribute in element.Attributes())
        {
            xml.Append(' ').Append(attribute.Name.LocalName).Append("=\"").Append(EscapeAttribute(attribute.Value)).Append('"');
        }

        // reindent only elements with children. preserve whitespace inside leaf elements.
        bool hasChildElements = element.Elements().Any();
        XNode[] children = hasChildElements
            ? element.Nodes().Where(n => n is not XText t || !string.IsNullOrWhiteSpace(t.Value)).ToArray()
            : element.Nodes().ToArray();
        if (children.Length == 0 || (!hasChildElements && children.All(n => n is XText t && t.Value.Length == 0)))
        {
            xml.Append("/>");
            return;
        }

        xml.Append('>');
        if (children.All(n => n is XText))
        {
            foreach (XNode child in children)
            {
                WriteNode(xml, child, level + 1, indent);
            }
        }
        else
        {
            foreach (XNode child in children)
            {
                xml.Append('\n').Insert(xml.Length, indent, level + 1);
                WriteNode(xml, child, level + 1, indent);
            }
            xml.Append('\n').Insert(xml.Length, indent, level);
        }
        xml.Append("</").Append(element.Name.LocalName).Append('>');
    }

    private static string EscapeText(string value) =>
        value.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");

    private static string EscapeAttribute(string value) =>
        EscapeText(value).Replace("\"", "&quot;").Replace("\n", "&#10;").Replace("\r", "&#13;").Replace("\t", "&#9;");
}
