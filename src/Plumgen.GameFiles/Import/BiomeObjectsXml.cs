using System.Xml.Linq;
using Plumgen.Core.Biomes;
using Plumgen.Core.Common;
using Plumgen.GameFiles.Presets;

namespace Plumgen.GameFiles.Import;

/// <summary>reads spawn entries from the four prop lists in a biome objects file.</summary>
internal static class BiomeObjectsXml
{
    // current and pre-next attribute names in preset order. the template category is stored separately.
    private static readonly string[] Attributes =
    [
        "Type", "Filename", "Placement", "MinHeight", "MaxHeight", "MinAngle", "MaxAngle", "MinScale", "MaxScale",
        "MinScaleY", "MaxScaleY", "PatchEdgeScaling", "MaxXZRotation", "MaxYRotation", "MaxRaise", "MaxLower",
        "DestroyedByPlayerShip", "DestroyedByTerrainEdit", "IsFloatingIsland", "CreaturesCanEat", "Coverage",
        "FlatDensity", "SlopeDensity", "SlopeMultiplier",
    ];

    private static readonly string[] AttributesBeforeNext =
    [
        "Type", "Filename", "Placement", "RestrictionsMinHeight", "RestrictionsMaxHeight", "RestrictionsMinAngle",
        "RestrictionsMaxAngle", "PositioningMinScale", "PositioningMaxScale", "PositioningMinScaleY",
        "PositioningMaxScaleY", "PositioningPatchEdgeScaling", "PositioningMaxXZRotation", "MaxYRotation", "MaxRaise",
        "MaxLower", "DestroyedByPlayerVehicle", "DestroyedByTerrainEdit", "IsFloatingIsland", "ObjectCreaturesCanEat",
        "PlacementCoverage", "PlacementFlatDensity", "PlacementSlopeDensity", "PlacementSlopeMultiplier",
    ];

    // attributes added in later game updates: the value they get when a file doesn't have them.
    private static readonly Dictionary<string, string> AddedLater = new()
    {
        ["DestroyedByTerrainEdit"] = "TRUE",
        ["MaxYRotation"] = "180",
        ["MaxRaise"] = "0",
        ["MaxLower"] = "0",
        ["IsFloatingIsland"] = "FALSE",
    };

    /// <summary>quick check before parsing a file: only biome objects files contain this text.</summary>
    public const string Marker = "GcObjectSpawnData";

    /// <summary>the props of each list, in file order (empty lists if the file has none).</summary>
    public static Dictionary<PropCategory, List<Prop>> ReadProps(XDocument document, ImportGameVersion version)
    {
        var props = Enum.GetValues<PropCategory>().ToDictionary(category => category, _ => new List<Prop>());
        foreach (PropCategory category in Enum.GetValues<PropCategory>())
        {
            // <Property name="Landmarks"> ... <Property value="GcObjectSpawnData"> (one per prop)
            IEnumerable<XElement> lists = GameXml.DescendantsNamed(document, category.ToString());
            IEnumerable<XElement> spawnData = lists.SelectMany(list => GameXml.Children(list).Where(IsOldSpawnData))
                .Concat(lists.SelectMany(list => GameXml.Children(list).Where(IsSpawnData)));
            foreach (XElement entry in spawnData)
            {
                props[category].Add(ReadProp(entry, category, version));
            }
        }
        return props;
    }

    private static bool IsOldSpawnData(XElement property) => GameXml.Value(property) == "GcObjectSpawnData.xml";

    private static bool IsSpawnData(XElement property) => GameXml.Value(property) == "GcObjectSpawnData";

    private static Prop ReadProp(XElement spawnData, PropCategory category, ImportGameVersion version)
    {
        // group values by trimmed name in file order. coverage and flat density can have a separate entry for each
        // graphics setting.
        ILookup<string, string?> values = GameXml.Descendants(spawnData)
            .ToLookup(property => (GameXml.Name(property) ?? "").Trim(), GameXml.Value);

        if (values.Contains("RestrictionsMinHeight") && !values.Contains("MinHeight"))
        {
            version = ImportGameVersion.BeforeNext;
        }
        string[] names = version == ImportGameVersion.BeforeNext ? AttributesBeforeNext : Attributes;
        var texts = new List<string>(PropValueList.ValueCount);
        for (int i = 0; i < names.Length; i++)
        {
            string key = names[i] switch
            {
                "CreaturesCanEat" when !values.Contains(names[i]) => "ObjectCreaturesCanEat",
                "PositioningMinScaleY" when !values.Contains(names[i]) => "PositioningMinYScale",
                "PositioningMaxScaleY" when !values.Contains(names[i]) => "PositioningMaxYScale",
                _ => names[i]
            };
            string? text = PickValue(values[key].ToArray(), names[i], category, version);
            if (text is null)
            {
                throw new FormatException($"A {category} prop has no '{names[i]}' value.");
            }
            texts.Add(text);
        }
        texts.Add(category.ToString()); // the template category: the list the prop was in
        return PropValueList.ToProp(texts, ValueList<Prop>.Empty);
    }

    private static string? PickValue(string?[] found, string name, PropCategory category, ImportGameVersion version)
    {
        if (version == ImportGameVersion.BeforeNext)
        {
            return PickValueBeforeNext(found, name, category);
        }
        if (found.Length == 0)
        {
            return AddedLater.GetValueOrDefault(name);
        }
        // choose the source quality level using the legacy import order.
        if (category == PropCategory.DetailObjects && found.Length > 2)
        {
            return found[1]; // detail objects: the second ("medium"): the first ("low") is too sparse
        }
        if (found.Length > 1)
        {
            return version == ImportGameVersion.WorldsPart2OrLater ? found[0] : found[1];
        }
        return found[0];
    }

    private static string? PickValueBeforeNext(string?[] found, string name, PropCategory category)
    {
        // supply defaults for fields missing from older formats.
        if (AddedLater.TryGetValue(name, out string? value))
        {
            return value;
        }
        if (found.Length == 0)
        {
            // vehicles didn't exist yet; "type" (instanced/single) came later too
            return name switch
            {
                "DestroyedByPlayerVehicle" or "ObjectCreaturesCanEat" => "TRUE",
                "Type" => "Instanced",
                _ => null,
            };
        }
        if (category == PropCategory.DetailObjects && found.Length > 2)
        {
            return found[2];
        }
        return found.Length > 1 ? found[1] : found[0];
    }
}
