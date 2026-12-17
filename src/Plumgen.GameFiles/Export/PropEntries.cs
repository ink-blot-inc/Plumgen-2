using System.Xml.Linq;
using Plumgen.Core.Biomes;
using Plumgen.Core.Common;

namespace Plumgen.GameFiles.Export;

/// <summary>
/// builds a spawn entry from the category template and applies model-specific rules for terrain alignment, collision
/// and colour.
/// </summary>
public sealed class PropEntries(PythonRandom random)
{
    // detail objects that sway in the wind, seen from far ('far' grass, its lod settings) or only close by
    private static readonly HashSet<string> WindyFarLowGrass = new(StringComparer.Ordinal)
    {
        "MODELS/PLANETS/BIOMES/COMMON/GRASS/NEWCROSSGRASS.SCENE.MBIN",
        "MODELS/PLANETS/BIOMES/COMMON/GRASS/NEWLUSHGRASS.SCENE.MBIN",
        "MODELS/PLANETS/BIOMES/COMMON/GRASS/BUBBLELUSHGRASS.SCENE.MBIN",
    };

    private static readonly HashSet<string> WindyFarGrass = new(StringComparer.Ordinal)
    {
        "MODELS/PLANETS/BIOMES/COMMON/GRASS/CROSSGRASS.SCENE.MBIN",
        "MODELS/PLANETS/BIOMES/COMMON/GRASS/NEWCROSSGRASS.SCENE.MBIN",
        "MODELS/PLANETS/BIOMES/COMMON/GRASS/NEWLUSHGRASS.SCENE.MBIN",
        "MODELS/PLANETS/BIOMES/COMMON/GRASS/BUBBLELUSHGRASS.SCENE.MBIN",
        "MODELS/PLANETS/BIOMES/TOXIC/SMALL/TOXICGRASS.SCENE.MBIN",
        "MODELS/PLANETS/BIOMES/COMMON/GRASS/BARRENGRASSSMALL.SCENE.MBIN",
        "MODELS/PLANETS/BIOMES/COMMON/GRASS/BARRENGRASSLARGE.SCENE.MBIN",
        "MODELS/PLANETS/BIOMES/UNDERWATER/DEEPWATER/SMALL/DEEPGLOWGRASS.SCENE.MBIN",
        "MODELS/PLANETS/BIOMES/UNDERWATER/DEEPWATER/SMALL/DEEPFLOATGLOWGRASS.SCENE.MBIN",
        "MODELS/PLANETS/BIOMES/BARREN/PLANTS/SCRUBGRASS.SCENE.MBIN",
        "MODELS/PLANETS/BIOMES/COMMON/FLOWERS/BUTTERCUP.SCENE.MBIN",
        "MODELS/PLANETS/BIOMES/COMMON/FLOWERS/SCABIOUS.SCENE.MBIN",
        "MODELS/PLANETS/BIOMES/COMMON/FLOWERS/YARROW.SCENE.MBIN",
        "MODELS/PLANETS/BIOMES/COMMON/GRASS/LONGALTGRASS.SCENE.MBIN",
        "MODELS/PLANETS/BIOMES/COMMON/GRASS/NEWSCRUBGRASS.SCENE.MBIN",
        "MODELS/PLANETS/BIOMES/COMMON/GRASS/TALLGRASSBILLBOARD.SCENE.MBIN",
        "MODELS/PLANETS/BIOMES/HQFROZEN/FOLIAGE/FROZENBUSHYGRASS.SCENE.MBIN",
        "MODELS/PLANETS/BIOMES/HQFROZEN/FOLIAGE/FROZENGRASSLARGE.SCENE.MBIN",
        "MODELS/PLANETS/BIOMES/LIVINGSHIP/SMALL/GLOWGRASS.SCENE.MBIN",
        "MODELS/PLANETS/BIOMES/BURNT/DETAIL/BURNTTALLGRASS.SCENE.MBIN",
        "MODELS/PLANETS/BIOMES/IRRADIATED/DETAIL/IRRADIATEDTALLGRASS.SCENE.MBIN",
        "MODELS/PLANETS/BIOMES/SUBZERO/DETAIL/SUBZEROTALLGRASS.SCENE.MBIN",
        "MODELS/PLANETS/BIOMES/NOXIOUS/DETAIL/NOXIOUSGRASS.SCENE.MBIN",
        "MODELS/PLANETS/BIOMES/NOXIOUS/DETAIL/NOXIOUSTALLGRASS.SCENE.MBIN",
        "MODELS/PLANETS/BIOMES/BURNT/BURNTREMIX/BURNTREMIXTALLGRASS.SCENE.MBIN",
        "MODELS/PLANETS/BIOMES/JUNGLE/DETAIL/JUNGLETALLGRASS.SCENE.MBIN",
        "MODELS/PLANETS/BIOMES/SUBZERO/REMIX/SUBZREMIXTALLGRASS.SCENE.MBIN",
    };

    private static readonly HashSet<string> WindyDetail = new(StringComparer.Ordinal)
    {
        "MODELS/PLANETS/BIOMES/BARREN/HQ/FOLIAGE/BARRENGRASSLARGE.SCENE.MBIN",
        "MODELS/PLANETS/BIOMES/BARREN/HQ/FOLIAGE/BARRENGRASSSMALL.SCENE.MBIN",
        "MODELS/PLANETS/BIOMES/BARREN/HQ/FOLIAGE/GROUNDFLOWER.SCENE.MBIN",
        "MODELS/PLANETS/BIOMES/BARREN/PLANTS/SCRUBGRASS.SCENE.MBIN",
        "MODELS/PLANETS/BIOMES/COMMON/GRASS/BUBBLELUSHGRASS.SCENE.MBIN",
        "MODELS/PLANETS/BIOMES/COMMON/GRASS/LONGALTGRASS.SCENE.MBIN",
        "MODELS/PLANETS/BIOMES/COMMON/GRASS/NEWCROSSGRASS.SCENE.MBIN",
        "MODELS/PLANETS/BIOMES/COMMON/GRASS/NEWLUSHGRASS.SCENE.MBIN",
        "MODELS/PLANETS/BIOMES/COMMON/GRASS/NEWSCRUBGRASS.SCENE.MBIN",
        "MODELS/PLANETS/BIOMES/COMMON/GRASS/TALLGRASSBILLBOARD.SCENE.MBIN",
        "MODELS/PLANETS/BIOMES/HQFROZEN/FOLIAGE/FROZENBUSHYGRASS.SCENE.MBIN",
        "MODELS/PLANETS/BIOMES/HQFROZEN/FOLIAGE/FROZENGRASSLARGE.SCENE.MBIN",
        "MODELS/PLANETS/BIOMES/LIVINGSHIP/SMALL/GLOWGRASS.SCENE.MBIN",
        "MODELS/PLANETS/BIOMES/COMMON/GRASS/BARRENGRASSLARGE.SCENE.MBIN",
        "MODELS/PLANETS/BIOMES/COMMON/GRASS/BARRENGRASSSMALL.SCENE.MBIN",
        "MODELS/PLANETS/BIOMES/COMMON/GRASS/CROSSGRASS.SCENE.MBIN",
        "MODELS/PLANETS/BIOMES/BURNT/DETAIL/BURNTTALLGRASS.SCENE.MBIN",
        "MODELS/PLANETS/BIOMES/FLORAL/MEDIUMPLANT/FOXGLOVE.SCENE.MBIN",
        "MODELS/PLANETS/BIOMES/FLORAL/SMALLPLANT/FLORALPLANTSMALL.SCENE.MBIN",
        "MODELS/PLANETS/BIOMES/FLORAL/SMALLPLANT/FLORALPLANTSMALL02.SCENE.MBIN",
        "MODELS/PLANETS/BIOMES/NOXIOUS/DETAIL/NOXIOUSGRASS.SCENE.MBIN",
        "MODELS/PLANETS/BIOMES/NOXIOUS/DETAIL/NOXIOUSTALLGRASS.SCENE.MBIN",
        "MODELS/PLANETS/BIOMES/SUBZERO/DETAIL/SUBZEROTALLGRASS.SCENE.MBIN",
        "MODELS/PLANETS/BIOMES/BURNT/BURNTREMIX/BURNTREMIXTALLGRASS.SCENE.MBIN",
        "MODELS/PLANETS/BIOMES/JUNGLE/DETAIL/JUNGLETALLGRASS.SCENE.MBIN",
        "MODELS/PLANETS/BIOMES/JUNGLE/DETAIL/TINYPLANTS.SCENE.MBIN",
        "MODELS/PLANETS/BIOMES/JUNGLE/SMALL/SMALLPLANT.SCENE.MBIN",
        "MODELS/PLANETS/BIOMES/SUBZERO/REMIX/SUBZREMIXTALLGRASS.SCENE.MBIN",
        "MODELS/PLANETS/BIOMES/RAINFOREST/SMALLPLANT/SMALLFLOWER01.SCENE.MBIN",
        "MODELS/PLANETS/BIOMES/HQLUSHULTRA/DECORATIVESMALLFLOWERS.SCENE.MBIN",
        "MODELS/PLANETS/BIOMES/COMMON/PLANTS/SMALLFLOWERS.SCENE.MBIN",
        "MODELS/PLANETS/BIOMES/COMMON/FLOWERS/BUTTERCUP.SCENE.MBIN",
        "MODELS/PLANETS/BIOMES/COMMON/FLOWERS/SCABIOUS.SCENE.MBIN",
        "MODELS/PLANETS/BIOMES/COMMON/FLOWERS/YARROW.SCENE.MBIN",
        "MODELS/PLANETS/BIOMES/TOXIC/SMALL/TOXICGRASS.SCENE.MBIN",
    };

    /// <summary>the entry of a prop of <paramref name="list"/>, the <paramref name="index"/>th written in that list.</summary>
    public XElement For(PropCategory list, Prop prop, int index) => list switch
    {
        PropCategory.DistantObjects => DistantObject(prop, index),
        PropCategory.Landmarks => Landmark(prop, index),
        PropCategory.Objects => Object(prop, index),
        _ => DetailObject(prop, index),
    };

    private XElement DistantObject(Prop prop, int index)
    {
        string path = prop.ModelPath.ToLowerInvariant();
        Dictionary<string, string> values = Values(prop, index);
        double maxScale = prop.MaxScale;
        bool moveToGround;
        if (maxScale < 0.7 || path.Contains("island", StringComparison.Ordinal))
        {
            moveToGround = true;
        }
        else if (maxScale >= 3 && (path.Contains("dracaena", StringComparison.Ordinal) || path.Contains("tree", StringComparison.Ordinal)))
        {
            moveToGround = false;
            CapAngle(prop, values);
        }
        else if (maxScale < 2.1 && (path.Contains("hqtree", StringComparison.Ordinal) || path.Contains("mediumtree1", StringComparison.Ordinal)))
        {
            moveToGround = true;
        }
        else if (Has(path, "yukka", "fern"))
        {
            moveToGround = true;
        }
        else if (Has(path, "building", "construct", "pyramid", "wrecks"))
        {
            moveToGround = false;
        }
        // the tree and dracaena exclusions apply only to the big-model match.
        else if (maxScale >= 1.5 || Has(path, "huge", "large")
                 || (path.Contains("big", StringComparison.Ordinal) && !path.Contains("dracaena", StringComparison.Ordinal) && !path.Contains("tree", StringComparison.Ordinal)))
        {
            moveToGround = false;
            CapAngle(prop, values);
        }
        else
        {
            moveToGround = true;
        }
        values["moveGrOnUpgr"] = moveToGround ? "true" : "false";
        (string samplers, _) = Samplers(path);
        return Entry("DistantObject", values, samplers);
    }

    private XElement Landmark(Prop prop, int index)
    {
        string path = prop.ModelPath.ToLowerInvariant();
        Dictionary<string, string> values = Values(prop, index);
        values["moveGrOnUpgr"] = MoveToGround(prop, path, values, bigScale: 2) ? "true" : "false";
        (string samplers, bool swapColours) = Samplers(path);
        values["swapPrimeForSecondColor"] = swapColours ? "true" : "false";
        return Entry("Landmark", values, samplers);
    }

    private static XElement Object(Prop prop, int index)
    {
        string path = prop.ModelPath.ToLowerInvariant();
        Dictionary<string, string> values = Values(prop, index);
        values["moveGrOnUpgr"] = MoveToGround(prop, path, values, bigScale: 1.5) ? "true" : "false";
        // cave rocks can use a grass placement and still need player collision.
        bool collide = !(Has(path, "mediumbush", "tiny", "grass", "gravel", "smallplant") ||
            (prop.Placement.Contains("grass", StringComparison.OrdinalIgnoreCase) &&
            !prop.Placement.Equals("cavegrassclump", StringComparison.OrdinalIgnoreCase)));
        values["collide_with_player"] = PythonBool(collide);
        return Entry("Object", values, null);
    }

    private XElement DetailObject(Prop prop, int index)
    {
        Dictionary<string, string> values = Values(prop, index);
        bool placedAsGrass = prop.Placement.ToUpperInvariant() == "GRASS";
        string? grass = (WindyFarLowGrass.Contains(prop.ModelPath) && placedAsGrass) || (WindyFarGrass.Contains(prop.ModelPath) && !placedAsGrass)
            ? "GrassFar"
            : WindyDetail.Contains(prop.ModelPath) ? "GrassNear" : null;
        if (grass is not null)
        {
            values["match_ground"] = PythonBool(random.RandInt(1, 3) == 1); // match the ground colour one third of the time.
            return Entry(grass, values, null);
        }
        string path = prop.ModelPath.ToLowerInvariant();
        // preserve collision for cave rocks that share a placement with grass.
        bool collide = !(Has(path, "mediumbush", "tiny", "grass", "gravel", "small") ||
            (prop.Placement.Contains("grass", StringComparison.OrdinalIgnoreCase) &&
            !prop.Placement.Equals("cavegrassclump", StringComparison.OrdinalIgnoreCase)));

        values["collide_with_player"] = PythonBool(collide);
        return Entry("Rock", values, null);
    }

    // large props can disappear when moved to upgraded terrain. keep them in place and cap the slope at 30 degrees.
    private static bool MoveToGround(Prop prop, string path, Dictionary<string, string> values, double bigScale)
    {
        double maxScale = prop.MaxScale;
        if (maxScale < 0.7 || path.Contains("island", StringComparison.Ordinal))
        {
            return true;
        }
        if (maxScale < 2.1 && (path.Contains("hqtree", StringComparison.Ordinal) || path.Contains("mediumtree1", StringComparison.Ordinal)))
        {
            return true;
        }
        if (Has(path, "yukka", "fern"))
        {
            return true;
        }
        if (Has(path, "building", "construct", "pyramid", "wrecks"))
        {
            return false;
        }
        if (maxScale >= bigScale || Has(path, "huge", "large", "big"))
        {
            CapAngle(prop, values);
            return false;
        }
        return true;
    }

    private static void CapAngle(Prop prop, Dictionary<string, string> values)
    {
        if (prop.MaxAngle > 30)
        {
            values["minAngle"] = "0";
            values["maxAngle"] = "30";
        }
    }

    // huge trees use an empty sampler. hq trees draw plant or rock colours with a 25% chance each. other draws retain
    // the original colours.
    private (string Samplers, bool SwapColours) Samplers(string path)
    {
        if (Has(path, "subzero/huge/hugetree", "burnt/huge/hugetree"))
        {
            return (ExportTemplates.Text("HugeTreeSamplers"), false);
        }
        if (!path.Contains("hqtreeref", StringComparison.Ordinal))
        {
            return ("", false);
        }
        long colours = random.RandInt(1, 4);
        string?[] plant = ["Plant", "0.247000", "0.207000", "0.182000", "7", "0.923000", "0.889000", "0.842000", "1", "0.770000", "0.201000", "0.270000", "3"];
        string?[] rock = ["Rock", "0.673000", "0.641000", "0.567000", "3", "0.930000", "0.891000", "0.838000", "2", "0.923000", "0.484000", "0.046000", "1"];
        string?[]? chosen = colours switch { 1 => plant, 2 => rock, _ => null };
        if (chosen is null)
        {
            return ("", true);
        }
        string[] keys = ["palette", "r1", "g1", "b1", "option_name1", "r2", "g2", "b2", "option_name2", "r3", "g3", "b3", "option_name3"];
        string samplers = ExportTemplates.Fill("HqTreeSamplers", keys.Zip(chosen).ToDictionary(pair => pair.First, pair => pair.Second!));
        return (samplers, colours != 1);
    }

    private static XElement Entry(string template, Dictionary<string, string> values, string? samplers) =>
        LxmlStyleWriter.Parse(ExportTemplates.Fill(template, values,
            samplers is null ? null : new Dictionary<string, string> { ["samplers_content"] = samplers }));

    // format prop values for the legacy xml templates.
    private static Dictionary<string, string> Values(Prop prop, int index) => new(StringComparer.Ordinal)
    {
        ["index"] = index.ToString(System.Globalization.CultureInfo.InvariantCulture),
        ["propType"] = prop.Type.ToString(),
        ["modelPath"] = prop.ModelPath,
        ["placem"] = prop.Placement,
        ["minHeight"] = PythonText.Repr(prop.MinHeight),
        ["maxHeight"] = PythonText.Repr(prop.MaxHeight),
        ["minAngle"] = PythonText.Repr(prop.MinAngle),
        ["maxAngle"] = PythonText.Repr(prop.MaxAngle),
        ["minScale"] = PythonText.Repr(prop.MinScale),
        ["maxScale"] = PythonText.Repr(prop.MaxScale),
        ["minScaleY"] = PythonText.Repr(prop.MinScaleY),
        ["maxScaleY"] = PythonText.Repr(prop.MaxScaleY),
        ["patchEdgeSc"] = PythonText.Repr(prop.PatchEdgeScaling),
        ["maxRotation"] = PythonText.Repr(prop.MaxXZRotation),
        ["maxYRotation"] = PythonText.Repr(prop.MaxYRotation),
        ["maxRaise"] = PythonText.Repr(prop.MaxRaise),
        ["maxLower"] = PythonText.Repr(prop.MaxLower),
        ["destroyableByShip"] = YesNo(prop.DestroyedByPlayerShip),
        ["destroyableByTerrEdit"] = YesNo(prop.DestroyedByTerrainEdit),
        ["isFloatingIsland"] = YesNo(prop.IsFloatingIsland),
        ["creatureCanEat"] = YesNo(prop.CreaturesCanEat),
        ["coverage"] = PythonText.Repr(prop.Coverage),
        ["flatDensity"] = PythonText.Repr(prop.FlatDensity),
        ["slopeDensity"] = PythonText.Repr(prop.SlopeDensity),
        ["slopeMultiplier"] = PythonText.Repr(prop.SlopeMultiplier),
    };

    private static string YesNo(bool value) => value ? "TRUE" : "FALSE";

    // preserve the original boolean spelling for byte-level comparisons.
    private static string PythonBool(bool value) => value ? "True" : "False";

    private static bool Has(string text, params string[] words) => words.Any(word => text.Contains(word, StringComparison.Ordinal));
}
