using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Plumgen.GameFiles.Export.HqTrees;

/// <summary>
/// applies <see cref="HqTreeSettings.Looks"/> to game materials. clone existing flags and samplers so new entries
/// follow the installed game's layout, including fields added in later releases.
/// </summary>
internal sealed partial class MaterialEditor
{
    private readonly XElement _exampleFlag;
    private readonly XElement _exampleSampler;

    // flag number -> the name in the game's files, e.g. "_f21_" -> "_f21_vertexcustom"
    private readonly Dictionary<string, string> _flagNamesInGame = new(StringComparer.Ordinal);

    /// <param name="materials">the game's materials (their roots), in order: the first flag and sampler are copied.</param>
    /// <exception cref="GameFilesException">none has a flag or a sampler to copy.</exception>
    public MaterialEditor(IEnumerable<XElement> materials)
    {
        XElement? exampleFlag = null, exampleSampler = null;
        foreach (XElement material in materials)
        {
            foreach (XElement flag in HqTreeXml.Items(material, "Flags"))
            {
                string name = (string?)flag.Element("Property")?.Attribute("value") ?? "";
                _flagNamesInGame.TryAdd(FlagNumber(name), name);
                exampleFlag ??= flag;
            }
            exampleSampler ??= HqTreeXml.Items(material, "Samplers").FirstOrDefault();
        }
        _exampleFlag = exampleFlag ?? throw new GameFilesException("None of the game's HQ tree materials has flags and textures to copy the layout from.");
        _exampleSampler = exampleSampler ?? throw new GameFilesException("None of the game's HQ tree materials has flags and textures to copy the layout from.");
    }

    /// <summary>flags the game renamed since 3.51: the name in the looks -> the name used instead (in order).</summary>
    public List<(string Old, string New)> RenamedFlags { get; } = [];

    public void ApplyLook(XElement material, MaterialLook look)
    {
        SetClass(material, look.Class);
        HqTreeXml.SetValue(material, "Shader", HqTreeSettings.LookShader);
        HqTreeXml.SetValue(material, "UseShaderMill", "false");
        HqTreeXml.ReplaceItems(HqTreeXml.Child(material, "Flags"), look.Flags.Select(MakeFlag));
        HqTreeXml.ReplaceItems(HqTreeXml.Child(material, "Samplers"), look.Textures.Select(MakeSampler));
    }

    // newer game versions nest the material class inside a class property.
    // older versions store it directly on the class property.
    private static void SetClass(XElement material, string className)
    {
        XElement? materialClass = HqTreeXml.Child(material, "Class");
        if (materialClass is null)
        {
            return;
        }
        (materialClass.Element("Property") ?? materialClass).SetAttributeValue("value", className);
    }

    private XElement MakeFlag(string flagName)
    {
        // the game's name for this flag number (the same, unless the game renamed it)
        string nameInGame = _flagNamesInGame.GetValueOrDefault(FlagNumber(flagName), flagName);
        if (nameInGame != flagName && !RenamedFlags.Contains((flagName, nameInGame)))
        {
            RenamedFlags.Add((flagName, nameInGame));
        }
        var flag = new XElement(_exampleFlag);
        flag.Element("Property")?.SetAttributeValue("value", nameInGame);
        return flag;
    }

    private XElement MakeSampler(LookTexture texture)
    {
        var sampler = new XElement(_exampleSampler);
        foreach ((string setting, string value) in HqTreeSettings.SamplerSettings)
        {
            HqTreeXml.SetValue(sampler, setting, value);
        }
        HqTreeXml.SetValue(sampler, "Name", texture.Sampler);
        HqTreeXml.SetValue(sampler, "Map", texture.Path);
        HqTreeXml.SetValue(sampler, "IsSRGB", texture.Srgb ? "true" : "false");
        return sampler;
    }

    // "_f21_vertexcustom" -> "_f21_"
    private static string FlagNumber(string flagName) => FlagNumberPattern().Match(flagName) is { Success: true } match ? match.Value : flagName;

    [GeneratedRegex(@"^_F\d+_")]
    private static partial Regex FlagNumberPattern();
}

/// <summary>helpers for reading and updating game xml properties and lists.</summary>
internal static class HqTreeXml
{
    /// <summary>the &lt;property name="..."&gt; directly inside <paramref name="element"/>, or null.</summary>
    public static XElement? Child(XElement element, string name) =>
        element.Elements("Property").FirstOrDefault(p => (string?)p.Attribute("name") == name);

    /// <summary>returns the entries in a list property or an empty sequence if absent.</summary>
    public static IEnumerable<XElement> Items(XElement element, string listName) =>
        Child(element, listName)?.Elements("Property") ?? [];

    /// <summary>updates the property if present. older formats may omit it.</summary>
    public static void SetValue(XElement element, string name, string value) => Child(element, name)?.SetAttributeValue("value", value);

    /// <summary>replaces a list's items, numbered from 0 (an empty list is written &lt;property name="flags"/&gt;).</summary>
    public static void ReplaceItems(XElement? list, IEnumerable<XElement> items)
    {
        if (list is null)
        {
            return;
        }
        list.RemoveNodes();
        int index = 0;
        foreach (XElement item in items)
        {
            item.SetAttributeValue("_index", (index++).ToString(System.Globalization.CultureInfo.InvariantCulture));
            list.Add(item);
        }
    }
}
