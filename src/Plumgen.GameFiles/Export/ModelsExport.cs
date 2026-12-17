using System.Xml.Linq;

namespace Plumgen.GameFiles.Export;

/// <summary>per-scene results and warnings for station collision updates.</summary>
/// <param name="Report">a line per scene (problems included).</param>
/// <param name="Problems">what needs checking, e.g. a scene the game no longer has.</param>
public sealed record StationPartsResult(IReadOnlyList<string> Report, IReadOnlyList<string> Problems);

/// <summary>
/// applies collision and foliage fixes to copies of the installed game's scenes. the export includes older props, tree
/// materials and station parts.
/// </summary>
public sealed class ModelsExport
{
    private readonly string _vanillaMxmls;

    /// <param name="vanillaMxmls">the extracted vanilla game files ('_extracted vanilla game files/mxmls').</param>
    public ModelsExport(string vanillaMxmls)
    {
        _vanillaMxmls = vanillaMxmls;
    }

    // updated scenes

    /// <summary>
    /// writes updated scenes to <paramref name="biomesFolder"/> and reports any changes that need review.
    /// </summary>
    /// <exception cref="InvalidDataException">a scene has no parts to add collisions to.</exception>
    public IReadOnlyList<string> WriteUpdatedScenes(string biomesFolder)
    {
        // some scenes get more than one change: each is loaded once, changed, then written
        var scenes = new Dictionary<string, XDocument>(StringComparer.Ordinal);
        var problems = new List<string>();
        XDocument Scene(string path)
        {
            if (!scenes.TryGetValue(path, out XDocument? scene))
            {
                scenes[path] = scene = LxmlStyleWriter.Load(Path.Combine(_vanillaMxmls, path));
            }
            return scene;
        }

        foreach (string path in BasicCollisionScenes)
        {
            AddCollisions(Scene(path), "BasicCollisions", path);
        }
        foreach ((string path, string oldMaterial) in OldLeavesMaterials)
        {
            if (!ReplaceMaterial(Scene(path), oldMaterial, NewLeavesMaterial))
            {
                problems.Add($"Leaves material not updated: {oldMaterial} isn't in {path} (changed by a game update?)");
            }
        }
        foreach ((string path, string collisions) in OwnCollisionScenes)
        {
            AddCollisions(Scene(path), collisions, path);
        }

        foreach ((string path, XDocument scene) in scenes)
        {
            LxmlStyleWriter.Save(scene, Path.Combine(biomesFolder, path));
        }
        return problems;
    }

    // the collision parts (a template) go after the scene's first part
    private static void AddCollisions(XDocument scene, string collisions, string path)
    {
        XElement firstPart = scene.Root!.Descendants("Property").FirstOrDefault(p => (string?)p.Attribute("value") == "TkSceneNodeData")
            ?? throw new InvalidDataException($"No parts (TkSceneNodeData) to add collisions to in {path}.");
        firstPart.AddAfterSelf(LxmlStyleWriter.Parse(ExportTemplates.Text(collisions)));
    }

    // replace all matching material references. return false if none matched.
    private static bool ReplaceMaterial(XDocument scene, string oldMaterial, string newMaterial)
    {
        bool replaced = false;
        IEnumerable<XElement> materials = scene.Descendants("Property")
            .Where(p => (string?)p.Attribute("name") == "Name" && (string?)p.Attribute("value") == "MATERIAL")
            .Select(name => name.Parent!)
            .Distinct()
            .ToList();
        foreach (XElement material in materials)
        {
            XElement? value = material.Descendants("Property").FirstOrDefault(p => (string?)p.Attribute("name") == "Value");
            if (value is not null && (string?)value.Attribute("value") == oldMaterial)
            {
                value.SetAttributeValue("value", newMaterial);
                replaced = true;
            }
        }
        return replaced;
    }

    // station parts

    /// <summary>
    /// the entity that makes a part solid (the same one plumgen's other collisions use).
    /// </summary>
    public const string PhysicsEntity = @"MODELS\PLANETS\BIOMES\COMMON\BUILDINGS\PARTS\BUILDABLEPARTS\SHAREDDATA\ENTITIES\PHYSICS.ENTITY.MBIN";

    /// <summary>the space station parts made solid, so they work as props on planets (as the game names them).</summary>
    public static readonly IReadOnlyList<string> StationParts =
    [
        "models/space/spacestation/modularparts/accs/podtower_acc.scene.mbin",
        "models/space/spacestation/modularparts/accs/toptower_acc.scene.mbin",
        "models/space/spacestation/modularpartstypeb/exterior/aerialsa.scene.mbin",
        "models/space/spacestation/modularpartstypeb/exterior/aerialsb.scene.mbin",
        "models/space/spacestation/modularpartstypeb/exterior/sphere.scene.mbin",
        "models/space/spacestation/modularpartstypeb/exterior/tower.scene.mbin",
    ];

    /// <summary>
    /// writes the solid station parts into <paramref name="biomesFolder"/>: each scene's top part (the first in its
    /// children) gets <see cref="PhysicsEntity"/> as its attachment, replacing the one it had or added after its first
    /// attribute.
    /// </summary>
    public StationPartsResult WriteStationParts(string biomesFolder)
    {
        var report = new List<string>();
        var problems = new List<string>();
        foreach (string part in StationParts)
        {
            string name = part[(part.LastIndexOf('/') + 1)..];
            string? file = VanillaFileOf(part);
            if (file is null)
            {
                problems.Add($"WARNING, {part} isn't in the game files (moved or renamed by a game update?)");
                continue;
            }
            XDocument scene = LxmlStyleWriter.Load(file);
            string done = AddPhysics(scene.Root!);
            (done.StartsWith("WARNING", StringComparison.Ordinal) ? problems : report).Add($"{name}: {done}");
            // match the tab indentation of the other model files.
            LxmlStyleWriter.Save(scene, Path.Combine(biomesFolder, part[..^".mbin".Length] + ".MXML"), indent: "\t");
        }
        return new StationPartsResult([.. report, .. problems], problems);
    }

    // the vanilla scene for a game path (mxml or exml), or null
    private string? VanillaFileOf(string gamePath)
    {
        string withoutExtension = Path.Combine(_vanillaMxmls, gamePath[..^".mbin".Length]);
        return new[] { ".MXML", ".mxml", ".EXML", ".exml" }.Select(extension => withoutExtension + extension).FirstOrDefault(File.Exists);
    }

    // returns what was done, for the report
    private static string AddPhysics(XElement root)
    {
        XElement? topPart = Child(root, "Children")?.Elements("Property").FirstOrDefault();
        if (topPart is null)
        {
            return "WARNING, not changed: the scene has no parts";
        }
        XElement attributes = Child(topPart, "Attributes")
            ?? throw new InvalidDataException("The scene's top part has no Attributes.");
        List<XElement> list = attributes.Elements("Property").ToList();
        XElement? attachment = list.FirstOrDefault(attribute => (string?)Child(attribute, "Name")?.Attribute("value") == "ATTACHMENT");
        if (attachment is not null)
        {
            XElement value = Child(attachment, "Value")!;
            string oldEntity = (string?)value.Attribute("value") ?? "";
            value.SetAttributeValue("value", PhysicsEntity);
            return $"replaced its attachment {oldEntity.Replace('\\', '/').Split('/')[^1]}";
        }

        // a new attribute, laid out like the game's, after the first one; then all numbered again from 0
        var newAttachment = new XElement("Property", new XAttribute("name", "Attributes"), new XAttribute("value", "TkSceneNodeAttributeData"),
            new XElement("Property", new XAttribute("name", "Name"), new XAttribute("value", "ATTACHMENT")),
            new XElement("Property", new XAttribute("name", "Value"), new XAttribute("value", PhysicsEntity)));
        list.Insert(Math.Min(1, list.Count), newAttachment);
        attributes.RemoveNodes();
        for (int i = 0; i < list.Count; i++)
        {
            list[i].SetAttributeValue("_index", i.ToString(System.Globalization.CultureInfo.InvariantCulture));
            attributes.Add(list[i]);
        }
        return "added an attachment";
    }

    // direct child property with the requested name
    private static XElement? Child(XElement element, string name) =>
        element.Elements("Property").FirstOrDefault(p => (string?)p.Attribute("name") == name);

    // scene paths

    // older props that get simple collisions (a cylinder)
    private static readonly string[] BasicCollisionScenes =
    [
        "models/planets/common/flags/martianflag02.scene.MXML",
        "models/planets/common/flags/martianflag01.scene.MXML",
        "models/planets/common/flags/martianflag03.scene.MXML",
        "models/planets/biomes/barren/largeprops/largeflag.scene.MXML",
        "models/planets/biomes/nevada/largeplants/deadtree01.scene.MXML",
        "models/planets/biomes/nevada/largeplants/deadtree02.scene.MXML",
        "models/planets/biomes/nevada/largeplants/largeplant01.scene.MXML",
        "models/planets/biomes/alien/largeplant/bendytree01.scene.MXML",
        "models/planets/biomes/alien/largeplant/largetree02.scene.MXML",
        "models/planets/biomes/alien/mediumprop/mediumprop01.scene.MXML",
        "models/planets/biomes/rainforest/largeplant/mediumtree1.scene.MXML",
        "models/planets/biomes/rainforest/largeplant/mediumtree2.scene.MXML",
        "models/planets/biomes/rainforest/largeplant/largeplant1.scene.MXML",
        "models/planets/biomes/rainforest/largeplant/mediumtree3.scene.MXML",
        "models/planets/biomes/rainforest/largeplant/smalltree1.scene.MXML",
        "models/planets/biomes/rainforest/largeplant/largetree1.scene.MXML",
        "models/planets/biomes/rainforest/largeplant/treevariants.scene.MXML",
        "models/planets/biomes/rainforest/largeplant/largemangrove.scene.MXML",
        "models/planets/biomes/rainforest/largeplant/smalltree1bent.scene.MXML",
        "models/planets/biomes/glowing/largeplant/medglowingtree1.scene.MXML",
        "models/planets/biomes/glowing/largeplant/smallglowingtree1.scene.MXML",
        "models/planets/biomes/common/trees/largetree1.scene.MXML",
        "models/planets/biomes/alpine/largeplant/smallspruce01.scene.MXML",
        "models/planets/biomes/nevada/largeplants/largeplant03.scene.MXML",
        "models/planets/biomes/alpine/largeplant/smallcedar01.scene.MXML",
        "models/planets/biomes/alpine/largeplant/mediumumbrella01.scene.MXML",
        "models/planets/biomes/alpine/largeplant/mediumspruce01.scene.MXML",
        "models/planets/biomes/alpine/largeplant/mediumdeadtree01.scene.MXML",
        "models/planets/biomes/alpine/largeplant/largespruce01.scene.MXML",
        "models/planets/biomes/woodland/largeplant/mediumoak1.scene.MXML",
        "models/planets/biomes/woodland/largeplant/largeoak1.scene.MXML",
    ];

    // trees whose leaves material is outdated, and that material
    private static readonly (string Scene, string OldMaterial)[] OldLeavesMaterials =
    [
        ("models/planets/biomes/alpine/largeplant/smallspruce01.scene.MXML", @"MODELS\PLANETS\BIOMES\ALPINE\LARGEPLANT\SMALLSPRUCE01\FIRLEAF.MATERIAL.MBIN"),
        ("models/planets/biomes/nevada/largeplants/largebush1.scene.MXML", @"MODELS\PLANETS\BIOMES\NEVADA\LARGEPLANTS\LARGEBUSH1\LARGEBUSHMAT.MATERIAL.MBIN"),
        ("models/planets/biomes/nevada/largeplants/largeplant03.scene.MXML", @"MODELS\PLANETS\BIOMES\NEVADA\LARGEPLANTS\LARGEPLANT03\BUSHLEAFMAT.MATERIAL.MBIN"),
        ("models/planets/biomes/alpine/largeplant/smallcedar01.scene.MXML", @"MODELS\PLANETS\BIOMES\ALPINE\LARGEPLANT\SMALLCEDAR01\LEAF01.MATERIAL.MBIN"),
        ("models/planets/biomes/alpine/largeplant/mediumumbrella01.scene.MXML", @"MODELS\PLANETS\BIOMES\ALPINE\LARGEPLANT\MEDIUMUMBRELLA01\LEAF01.MATERIAL.MBIN"),
        ("models/planets/biomes/alpine/largeplant/mediumspruce01.scene.MXML", @"MODELS\PLANETS\BIOMES\ALPINE\LARGEPLANT\MEDIUMSPRUCE01\FIRLEAF.MATERIAL.MBIN"),
        ("models/planets/biomes/alpine/largeplant/mediumdeadtree01.scene.MXML", @"MODELS\PLANETS\BIOMES\ALPINE\LARGEPLANT\MEDIUMDEADTREE01\DEADLEAFMAT.MATERIAL.MBIN"),
        ("models/planets/biomes/alpine/largeplant/largespruce01.scene.MXML", @"MODELS\PLANETS\BIOMES\ALPINE\LARGEPLANT\LARGESPRUCE01\MEDIUMSPRUCE01_FIRLEAF.MATERIAL.MBIN"),
        ("models/planets/biomes/alpine/largeplant/largefir01.scene.MXML", @"MODELS\PLANETS\BIOMES\ALPINE\LARGEPLANT\LARGEFIR01\FIRMAT.MATERIAL.MBIN"),
    ];

    private const string NewLeavesMaterial = @"MODELS\PLANETS\BIOMES\COMMON\TREES\MEDIUMTREE1\TRUNKABILLBOARD_NEWLEAFMAT.MATERIAL.MBIN";

    // props that get collisions shaped for them (a template each)
    private static readonly (string Scene, string Collisions)[] OwnCollisionScenes =
    [
        ("models/planets/snow/constructs/construct01.scene.MXML", "Construct01Collisions"),
        ("models/planets/biomes/rainforest/largecreature/diplodocus/diplodocus.scene.MXML", "DiploCollisions"),
        ("models/planets/biomes/rainforest/largecreature/diplodocus/diplodocusalien.scene.MXML", "DiploCollisions"),
        ("models/planets/biomes/rainforest/largecreature/diplodocus/diplopose.scene.MXML", "DiploCollisions"),
        ("models/planets/biomes/nevada/largeprop/largepyramid.scene.MXML", "LargePyramidCollisions"),
        ("models/planets/biomes/alpine/largeplant/largefir01.scene.MXML", "LargeFir01Collisions"),
        ("models/space/wrecks/debris/panel.scene.MXML", "PanelCollisions"),
        ("models/planets/biomes/crystal/largeprop/giantcube.scene.MXML", "GiantCubeCollisions"),
        ("models/planets/biomes/crystal/smallprop/tinycubes.scene.MXML", "TinyCubesCollisions"),
        ("models/planets/biomes/crystal/largeprop/giantspike.scene.MXML", "GiantSpikeCollisions"),
        ("models/planets/biomes/crystal/largeprop/pillar1.scene.MXML", "Pillar1Collisions"),
        ("models/planets/biomes/crystal/largeprop/squatpillar1.scene.MXML", "SquatPillar1Collisions"),
        ("models/planets/biomes/rainforest/mediumcreature/antelope/antelope.scene.MXML", "AntelopeCollisions"),
        ("models/common/characters/astronaut/astronaut01.scene.MXML", "Astronaut01Collisions"),
        ("models/common/robots/walker.scene.MXML", "WalkerCollisions"),
        ("models/planets/biomes/rainforest/largeplant/smalltree3.scene.MXML", "SmallTree3Collisions"),
        ("models/planets/biomes/common/buildings/monuments/stargatemain.scene.MXML", "StargateMainCollisions"),
        ("models/planets/biomes/common/buildings/monuments/stargatesmall.scene.MXML", "StargateSmallCollisions"),
        ("models/planets/biomes/underwater/updateprops/sailplant.scene.MXML", "SailPlantCollisions"),
    ];
}
