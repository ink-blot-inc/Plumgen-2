using System.Security.Cryptography;
using System.Text.Json;
using System.Xml.Linq;
using Plumgen.Core.Biomes;
using Plumgen.Core.Planets;
using Plumgen.GameFiles.Export;
using Plumgen.GameFiles.GameData;
using Plumgen.GameFiles.Import;
using Plumgen.GameFiles.Spawner;

namespace Plumgen.GameFiles.Tests.Export;

/// <summary>checks spawner output for both vanilla settings and the edited fixture.</summary>
public class SpawnerExportTests
{
    private static readonly string Vanilla = RepoFiles.Vanilla;

    private static readonly Lazy<JsonElement> Expected = new(() =>
        JsonDocument.Parse(File.ReadAllText(TestData.PathOf("Export", "expected-spawner.json"))).RootElement);

    [Fact]
    public void Repeated_placements_survive_spawner_export_and_import_in_order()
    {
        using var folder = new TemporaryFolder();
        var sub = new SubBiome(@"_BIOMES Xmls Folder Goes Here\BIOMES\custom\test.MXML");
        var row = new TileTypeRow("Base", 1);
        sub.TileTypes.Add(row);
        var forest = new Biome("Biomes/My Mod/Forest");
        var grass = new Biome("Biomes/My Mod/Grass");
        Assert.Equal(2, SpawnerEdits.AddBiomes(row, [forest, grass]));
        Assert.Equal(1, SpawnerEdits.AddBiomes(row, [forest], allowDuplicates: true));
        Assert.Equal(0, SpawnerEdits.AddBiomes(row, [forest]));

        string source = Path.Combine(folder.Path, "source.MXML");
        File.WriteAllText(source, "<Data><Property name=\"ExternalObjectLists\"/></Data>");
        new SpawnerExport(Vanilla).WriteSubBiome(sub, folder.Path, source);
        var document = XDocument.Load(Path.Combine(folder.Path, SpawnerExport.FileOf(sub)));
        var imported = Assert.Single(TileTypesXml.ReadRows(document, "ExternalObjectLists"));
        Assert.Equal([row.ObjectFiles[0], row.ObjectFiles[1], row.ObjectFiles[0]], imported.ObjectFiles);
    }

    [Theory]
    [InlineData("vanilla")]
    [InlineData("edited")]
    public void The_spawner_files_are_byte_for_byte_the_Python_apps(string name)
    {
        RepoFiles.RequireGameFiles();
        JsonElement expected = Expected.Value.EnumerateArray().Single(c => c.GetProperty("case").GetString() == name);
        SpawnerSettings spawner = name == "vanilla" ? VanillaSpawner.Load() : SpawnerSettingsFile.Load(TestData.PathOf("Export", "spawner-edited.json"));
        using var folder = new TemporaryFolder();
        var export = new SpawnerExport(Vanilla);

        foreach (SubBiome subBiome in spawner.SubBiomes)
        {
            Assert.True(SpawnerExport.IsVanilla(subBiome), subBiome.Filename);
            export.WriteSubBiome(subBiome, folder.Path);
        }
        export.WriteBiomeFileNames(spawner, folder.Path);

        Dictionary<string, string> written = Directory.EnumerateFiles(folder.Path, "*", SearchOption.AllDirectories)
            .ToDictionary(path => Path.GetRelativePath(folder.Path, path).Replace('\\', '/'), Fingerprint);
        Dictionary<string, string> python = expected.GetProperty("files").EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetString()!);
        Assert.Equal(python.Keys.Order(), written.Keys.Order());
        Assert.All(python, file => Assert.True(file.Value == written[file.Key], $"{file.Key} differs from the Python app's"));
    }

    [Theory]
    [InlineData(@"_BIOMES Xmls Folder Goes Here\BIOMES\barren\barrenbiome.MXML", "metadata/simulation/solarsystem/BIOMES/barren/barrenbiome.MXML")]
    [InlineData("_BIOMES Xmls Folder Goes Here//BIOMES/lush/lushbiome.exml", "metadata/simulation/solarsystem/BIOMES/lush/lushbiome.MXML")]
    [InlineData(@"C:\Mods\_BIOMES Xmls Folder Goes Here\BIOMES\MyMod\Mine.MXML", "metadata/simulation/solarsystem/BIOMES/MyMod/Mine.MXML")]
    public void A_sub_biome_file_goes_under_the_games_folder(string filename, string expected) =>
        Assert.Equal(expected, SpawnerExport.FileOf(new SubBiome(filename)));

    [Theory]
    [InlineData(@"_BIOMES Xmls Folder Goes Here\BIOMES\Barren\BarrenBiome.MXML", true)]
    [InlineData("_BIOMES Xmls Folder Goes Here/BIOMES/weird/shards/shardsbiome.MXML", true)]
    [InlineData(@"_BIOMES Xmls Folder Goes Here\BIOMES\MyMod\mybiome.MXML", false)]
    public void Only_the_games_own_sub_biome_files_are_vanilla(string filename, bool vanilla) =>
        Assert.Equal(vanilla, SpawnerExport.IsVanilla(new SubBiome(filename)));

    [Fact]
    public void A_file_without_the_tile_type_list_is_refused()
    {
        using var folder = new TemporaryFolder();
        string source = Path.Combine(folder.Path, "odd.MXML");
        File.WriteAllText(source, "<Data><Property name=\"Other\"/></Data>");

        var error = Assert.Throws<InvalidDataException>(() =>
            new SpawnerExport(Vanilla).WriteSubBiome(new SubBiome(@"_BIOMES Xmls Folder Goes Here\BIOMES\x\odd.MXML"), folder.Path, source));
        Assert.Contains("ExternalObjectLists", error.Message, StringComparison.Ordinal);
    }

    private static string Fingerprint(string path) => Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(path)))[..16];
}
