using System.Security.Cryptography;
using System.Text.Json;
using Plumgen.Core.Biomes;
using Plumgen.Core.Common;
using Plumgen.GameFiles.Export;
using Plumgen.GameFiles.Presets;

namespace Plumgen.GameFiles.Tests.Export;

/// <summary>
/// compares exported biome files byte for byte with reference outputs for presets and seeded prop colours.
/// </summary>
public class BiomeObjectsExportTests
{
    private static readonly string Vanilla = RepoFiles.Vanilla;

    private static readonly Lazy<JsonElement> Expected = new(() =>
        JsonDocument.Parse(File.ReadAllText(TestData.PathOf("Export", "expected-export.json"))).RootElement);

    public static TheoryData<int> Cases()
    {
        var cases = new TheoryData<int>();
        for (int i = 0; i < Expected.Value.GetArrayLength(); i++)
        {
            cases.Add(i);
        }
        return cases;
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void The_biome_files_match_the_reference_exports(int index)
    {
        JsonElement expected = Expected.Value[index];
        using var folder = new TemporaryFolder();
        var export = new BiomeObjectsExport(Vanilla, new PythonRandom(expected.GetProperty("seed").GetInt64()));
        List<Biome> biomes = expected.GetProperty("presets").GetBoolean() ? PresetBiomes() : [];
        biomes.Add(SpecialCases());

        foreach (Biome biome in biomes)
        {
            export.Write(biome, Path.Combine(folder.Path, "Biomes"));
        }

        Dictionary<string, string> written = Directory.EnumerateFiles(folder.Path, "*", SearchOption.AllDirectories)
            .ToDictionary(path => Path.GetRelativePath(folder.Path, path).Replace('\\', '/'), Fingerprint);
        Dictionary<string, string> python = expected.GetProperty("files").EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetString()!);
        Assert.Equal(python.Keys.Order(), written.Keys.Order());
        Assert.All(python, file => Assert.True(file.Value == written[file.Key], $"{file.Key} differs from the Python app's"));
    }

    // foundation_cavebiomefull deliberately differs from the old exporter. its reference hash
    // includes five solid cave props on cavegrassclump. all other bytes still match.
    [Fact]
    public void Cave_rocks_keep_player_collisions_on_grass_placements()
    {
        Biome cave = BiomePresetFile.Load(RepoFiles.PathOf("Content", "_Presets", "Foundation_Cavebiomefull.json"));
        var document = new BiomeObjectsExport(Vanilla, new PythonRandom(1)).Build(cave);
        string[] solid = document.Descendants("Property")
            .Where(p => (string?)p.Attribute("value") == "GcObjectSpawnData")
            .Where(p => p.Elements().Any(e => (string?)e.Attribute("name") == "Placement" && (string?)e.Attribute("value") == "CAVEGRASSCLUMP"))
            .Where(p => p.Elements().Any(e => (string?)e.Attribute("name") == "CollideWithPlayer" && (string?)e.Attribute("value") == "True"))
            .Select(p => (string)p.Descendants().First(e => (string?)e.Attribute("name") == "Filename").Attribute("value")!)
            .Select(path => path.Split('/')[^1].Split('.')[0]).ToArray();
        Assert.Equal(["STALACTITES", "LARGEFUNGHI", "MEDIUMSTALAGTITES", "STALAGMITES", "MEDIUMPLANT"], solid);
    }

    private static string Fingerprint(string path) => Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(path)))[..16];

    private static List<Biome> PresetBiomes() => Directory.EnumerateFiles(RepoFiles.PathOf("Content", "_Presets")).Order(StringComparer.Ordinal).Select(path =>
    {
        Biome biome = BiomePresetFile.Load(path);
        biome.Name = "Biomes/Export Test/" + Path.GetFileNameWithoutExtension(path);
        return biome;
    }).ToList();

    private static Prop P(string model, string placement = "FLORACLUMP", double maxScale = 1.2, double maxAngle = 40) => new()
    {
        ModelPath = model,
        Placement = placement,
        MinHeight = -1,
        MaxHeight = 128,
        MinAngle = 0,
        MaxAngle = maxAngle,
        MinScale = 0.8,
        MaxScale = maxScale,
        MinScaleY = 1,
        MaxScaleY = 1,
        PatchEdgeScaling = 0,
        MaxXZRotation = 5,
        MaxYRotation = 180,
        DestroyedByPlayerShip = true,
        DestroyedByTerrainEdit = true,
        IsFloatingIsland = false,
        CreaturesCanEat = false,
        Coverage = 0.3,
        FlatDensity = 0.004,
        SlopeDensity = 0.004,
        SlopeMultiplier = 1,
        TemplateCategory = PropCategory.Landmarks,
    };

    // use the same mix of prop categories as the reference fixture.
    private static Biome SpecialCases()
    {
        const string Hq = "MODELS/PLANETS/BIOMES/HQLUSH/HQTREES/HQTREEREF.SCENE.MBIN";
        var biome = new Biome("Biomes/Export Test/Special Cases_Lush");
        biome.DistantObjects.AddRange([P(Hq), P("MODELS/PLANETS/BIOMES/SUBZERO/HUGE/HUGETREE.SCENE.MBIN", maxScale: 4, maxAngle: 45),
            P("MODELS/PLANETS/BIOMES/BARREN/HQ/ISLANDLARGE.SCENE.MBIN", maxScale: 0.5), P(Hq, maxScale: 3.5)]);
        biome.Landmarks.AddRange([.. Enumerable.Range(0, 6).Select(_ => P(Hq)), P("MODELS/PLANETS/BIOMES/COMMON/BUILDINGS/BUILDING.SCENE.MBIN", maxScale: 2.5), P("NOT A MODEL")]);
        biome.Objects.AddRange([P("MODELS/PLANETS/BIOMES/COMMON/GRASS/TALLGRASS.SCENE.MBIN", placement: "GRASS"),
            P("MODELS/PLANETS/BIOMES/BARREN/ROCKS/LARGEROCK.SCENE.MBIN", maxScale: 2, maxAngle: 50)]);
        biome.DetailObjects.AddRange([P("MODELS/PLANETS/BIOMES/COMMON/GRASS/NEWCROSSGRASS.SCENE.MBIN", placement: "GRASS"),
            P("MODELS/PLANETS/BIOMES/COMMON/GRASS/NEWCROSSGRASS.SCENE.MBIN", placement: "GRASSCLUMP"),
            P("MODELS/PLANETS/BIOMES/COMMON/FLOWERS/YARROW.SCENE.MBIN"), P("MODELS/PLANETS/BIOMES/COMMON/ROCKS/SMALL/SMALLROCK.SCENE.MBIN"),
            P("MODELS/PLANETS/BIOMES/COMMON/ROCKS/MEDIUM/MEDIUMROCK.SCENE.MBIN"),
            .. Enumerable.Range(0, 5).Select(_ => P("MODELS/PLANETS/BIOMES/COMMON/GRASS/BUBBLELUSHGRASS.SCENE.MBIN", placement: "GRASS"))]);
        return biome;
    }
}
