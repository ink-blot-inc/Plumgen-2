using System.Xml;
using System.Xml.Linq;

namespace Plumgen.GameFiles.Import;

/// <summary>reads named properties in mxml and exml game files.</summary>
internal static class GameXml
{
    // game files need no document types or external resources, including mods from other users.
    private static XmlReaderSettings ReaderSettings => new() { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 128L * 1024 * 1024 };

    public static XDocument Parse(string text, LoadOptions options = LoadOptions.None)
    {
        using var input = new StringReader(text);
        using XmlReader reader = XmlReader.Create(input, ReaderSettings);
        return XDocument.Load(reader, options);
    }

    // a template must be detached. adding an element with an existing parent makes linq to xml
    // clone it, so later edits to the original would never reach the export.
    public static XElement ParseTemplate(string text)
    {
        using var input = new StringReader(text);
        using XmlReader reader = XmlReader.Create(input, ReaderSettings);
        return XElement.Load(reader, LoadOptions.PreserveWhitespace);
    }

    public static XDocument Load(string path, LoadOptions options)
    {
        using var input = File.OpenRead(path);
        return Load(input, options);
    }

    internal static XDocument Load(Stream input, LoadOptions options = LoadOptions.None)
    {
        using XmlReader reader = XmlReader.Create(input, ReaderSettings);
        return XDocument.Load(reader, options);
    }

    public static string? Name(XElement property) => (string?)property.Attribute("name");

    public static string? Value(XElement property) => (string?)property.Attribute("value");

    /// <summary>the direct child &lt;property&gt;s of <paramref name="property"/>.</summary>
    public static IEnumerable<XElement> Children(XElement property) => property.Elements("Property");

    /// <summary>every &lt;property&gt; inside <paramref name="property"/>, at any depth, in file order.</summary>
    public static IEnumerable<XElement> Descendants(XContainer property) => property.Descendants("Property");

    /// <summary>the first direct child named <paramref name="name"/>, or null.</summary>
    public static XElement? Child(XElement property, string name) =>
        Children(property).FirstOrDefault(child => Name(child) == name);

    /// <summary>
    /// returns direct children matching <paramref name="typeName"/>. read legacy entries with the .xml suffix first.
    /// </summary>
    public static IEnumerable<XElement> ChildrenOfType(XElement property, string typeName) =>
        Children(property).Where(child => Value(child) == typeName + ".xml")
            .Concat(Children(property).Where(child => Value(child) == typeName));

    /// <summary>
    /// finds all descendant properties named <paramref name="name"/> in <paramref name="container"/>.
    /// </summary>
    public static IEnumerable<XElement> DescendantsNamed(XContainer container, string name) =>
        Descendants(container).Where(property => Name(property) == name);
}
