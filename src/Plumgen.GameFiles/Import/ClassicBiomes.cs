using System.Text;
using System.Xml.Linq;
using Plumgen.GameFiles.MbinCompiler;

namespace Plumgen.GameFiles.Import;

// pre-next mod compilers used the guid field for text. read just the fields the
// editor uses from known layouts, without downloading or launching old executables.
internal sealed class ClassicBiomes(byte[] data, ClassicBiomes.Era era)
{
    internal enum Era { Launch, Foundation, Pathfinder, Atlas }
    private static readonly string[] Tiles = ["Air", "Base", "Rock", "Mountain", "Underwater", "Cave", "Dirt", "Liquid", "Substance"];
    private const int Body = 96;
    private int _remaining = 10_000;

    internal static byte[]? Read(MbinSignature header, byte[] bytes)
    {
        if (header.Format != 2500 || bytes[6] != 0)
        {
            return null;
        }
        ReadOnlySpan<byte> tag = bytes.AsSpan(8, 16);
        Era era;
        if (tag.SequenceEqual("MBINCompiler1.0\0"u8))
        {
            era = Era.Launch;
        }
        else if (tag.StartsWith("MBINCver"u8) && Version.TryParse(Encoding.ASCII.GetString(tag[8..]).TrimEnd('\0'), out var version)
            && version.Major == 1 && version.Minor is >= 10 and <= 38)
        {
            era = version.Minor switch
            {
                <= 13 => Era.Foundation,
                >= 20 and <= 24 => Era.Pathfinder,
                >= 30 => Era.Atlas,
                _ => throw Invalid()
            };
        }
        else
        {
            return null;
        }

        var reader = new ClassicBiomes(bytes, era);
        var root = new XElement("Data", new XAttribute("template", header.Template!));
        switch (header.Template)
        {
            case "GcExternalObjectList":
                reader.Objects(root);
                break;
            case "GcBiomeFileList":
                reader.Planets(root);
                break;
            case "GcBiomeData":
                // tile mappings alone are not a current-game weather/terrain template.
                root.SetAttributeValue("requiresVanillaTemplate", true);
                reader.Rows(root, "ExternalObjectLists", era == Era.Atlas ? 0x370 : 0x380,
                    era switch { Era.Launch => 0x408, Era.Atlas => 0x400, _ => 0x410 });
                break;
            default:
                return null;
        }
        return Encoding.UTF8.GetBytes(root.ToString(SaveOptions.DisableFormatting));
    }

    private void Objects(XElement root)
    {
        var (stride, placement, scale, eat) = era switch
        {
            Era.Launch => (0x378, 0x2C4, 0x348, 0x366),
            Era.Foundation => (0x388, 0x2D8, 0x358, 0x376),
            Era.Pathfinder => (0x398, 0x2D8, 0x358, 0x378),
            _ => (0x3B0, 0x2D8, 0x36C, 0x38C)
        };
        int coverage = era == Era.Launch ? 0x2EC : 0x2FC;
        string[] categories = ["Landmarks", "Objects", "DetailObjects"];
        for (int i = 0; i < categories.Length; i++)
        {
            var list = Property(categories[i]);
            root.Add(list);
            foreach (int at in Records(16 * (i + 1), stride, 0x50))
            {
                var prop = new XElement("Property", new XAttribute("value", "GcObjectSpawnData.xml"));
                list.Add(prop);
                prop.Add(Property("Type", Int(at) switch { 0 => "Instanced", 1 => "Single", _ => throw Invalid() }),
                    Property("Filename", Text(at + 8, 128)), Property("Placement", Text(at + placement, 16)),
                    Property("ObjectCreaturesCanEat", Flag(at + eat)));
                if (era >= Era.Pathfinder)
                {
                    prop.Add(Property("DestroyedByPlayerVehicle", Flag(at + eat - 1)));
                }
                Add("PlacementCoverage", coverage);
                Add("PlacementFlatDensity", coverage + 4);
                Add("PlacementSlopeDensity", coverage + 8);
                Add("PlacementSlopeMultiplier", coverage + 12);
                Add("RestrictionsMinHeight", coverage + 24);
                Add("RestrictionsMaxHeight", coverage + 28);
                Add("RestrictionsMinAngle", coverage + 36);
                Add("RestrictionsMaxAngle", coverage + 40);
                Add("PositioningMinScale", scale);
                Add("PositioningMaxScale", scale + 4);
                Add("PositioningMinScaleY", scale + 8);
                Add("PositioningMaxScaleY", scale + 12);
                Add("PositioningPatchEdgeScaling", scale + 20);
                Add("PositioningMaxXZRotation", scale + 24);
                void Add(string name, int offset) => prop.Add(Property(name, Number(at + offset)));
            }
        }
    }

    private void Planets(XElement root)
    {
        bool atlas = era == Era.Atlas;
        string[] types = ["Lush", "Toxic", "Scorched", "Radioactive", "Frozen", "Barren", "Dead", "Weird", "Test", "All"];
        var files = Property("BiomeFiles");
        root.Add(files);
        for (int i = 0; i < (atlas ? 10 : 9); i++)
        {
            var planet = Property(types[!atlas && i >= 7 ? i + 1 : i]);
            files.Add(planet);
            IEnumerable<int> names = atlas ? Records(16 * i, 128, 0xC0) : [Body + 128 * i];
            foreach (int offset in names)
            {
                string path = Text(offset, 128);
                if (path.Length != 0)
                {
                    planet.Add(new XElement("Property", new XAttribute("value", "NMSString0x80.xml"), Property("Value", path)));
                }
            }
        }
        Rows(root, "CommonExternalObjectLists", atlas ? 0xA0 : 0x480, atlas ? 0xC0 : 0x4A0);
    }

    private void Rows(XElement root, string name, int offset, int size)
    {
        var list = Property(name);
        root.Add(list);
        int prefix = era == Era.Launch ? 16 : 32;
        foreach (int at in Records(offset, prefix + 0x210, size))
        {
            int tile = Int(at + prefix + 4);
            if ((uint)tile >= Tiles.Length)
            {
                throw Invalid();
            }
            var options = Property("Options");
            for (int i = 0; i < 4; i++)
            {
                options.Add(new XElement("Property", new XAttribute("value", Text(at + prefix + 8 + i * 128, 128))));
            }
            var type = Property("TileType");
            type.Add(Property("TileType", Tiles[tile]));
            list.Add(new XElement("Property", new XAttribute("value", "GcExternalObjectListOptions.xml"),
                Property("Probability", Number(at + prefix)), type, options));
        }
    }

    // list pointers are relative to their own descriptor. bound both the byte
    // range and the total expansion, including duplicate/overlapping pointers.
    private IEnumerable<int> Records(int offset, int stride, int fixedSize)
    {
        int at = Body + offset;
        if (data.Length < Body + fixedSize || data[at + 12] != 1)
        {
            throw Invalid();
        }
        long delta = BitConverter.ToInt64(data, at);
        int count = Int(at + 8);
        if (count == 0 && delta == 0)
        {
            yield break;
        }
        if (count <= 0 || count > _remaining || delta < fixedSize - offset || delta > data.Length - at - (long)count * stride)
        {
            throw Invalid();
        }
        _remaining -= count;
        for (int i = 0; i < count; i++)
        {
            yield return at + (int)delta + i * stride;
        }
    }

    private int Int(int at) => BitConverter.ToInt32(data, at);
    private bool Flag(int at) => data[at] switch { 0 => false, 1 => true, _ => throw Invalid() };

    private float Number(int at)
    {
        float value = BitConverter.ToSingle(data, at);
        return float.IsFinite(value) ? value : throw Invalid();
    }

    private string Text(int at, int length)
    {
        if (at > data.Length - length)
        {
            throw Invalid();
        }
        ReadOnlySpan<byte> field = data.AsSpan(at, length);
        int end = field.IndexOf((byte)0);
        if (end >= 0)
        {
            field = field[..end];
        }
        return field.ContainsAnyExceptInRange((byte)32, (byte)126) ? throw Invalid() : Encoding.ASCII.GetString(field);
    }

    private static XElement Property(string name, object? value = null) =>
        new("Property", new XAttribute("name", name), value is null ? null : new XAttribute("value", value));

    private static InvalidDataException Invalid() => new("Unrecognized pre-NEXT biome data. Try importing the original EXML.");
}
