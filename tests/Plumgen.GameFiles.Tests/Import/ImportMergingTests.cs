using Plumgen.Core.Common;
using Plumgen.Core.Planets;
using Plumgen.GameFiles.Import;

namespace Plumgen.GameFiles.Tests.Import;

/// <summary>covers multi-mod merge order, custom root normalization and preservation of planet weights.</summary>
public class ImportMergingTests
{
    private static readonly string OneMod = TestData.PathOf("Import", "BeforeNext", "_BIOMES Xmls Folder Goes Here", "BIOMES");

    [Fact]
    public void Numbered_BIOMES_folders_merge_their_tile_types_and_lists()
    {
        using var temporary = new TemporaryFolder();
        string importFolder = temporary.File("_BIOMES Xmls Folder Goes Here");
        CopyFolder(OneMod, Path.Combine(importFolder, "BIOMES"));
        CopyFolder(OneMod, Path.Combine(importFolder, "2BIOMES"));

        ImportResult result = Import(importFolder);

        // both mods' biomes, with the same name (each mod has one)
        Assert.Equal(["Biomes/Lush/Lushobjectsfull", "Biomes/Lush/Lushobjectsfull"], result.Biomes.Select(b => b.Name));

        // one sub-biome: the same file in both mods, each row with both mods' files
        SubBiome lush = Assert.Single(result.Spawner.SubBiomes);
        Assert.Equal("_BIOMES Xmls Folder Goes Here/BIOMES/LUSH/LUSHBIOME.EXML", lush.Filename);
        Assert.Equal(["Base", "Base2"], lush.TileTypes.Select(row => row.Name));
        Assert.Equal(2, lush.TileTypes[0].ObjectFiles.Count);
        Assert.Equal(4, lush.TileTypes[1].ObjectFiles.Count);

        // planet types and start planets aren't repeated
        Assert.Equal(["Lush", "Barren"], result.Spawner.PlanetTypes.Select(p => p.Name));
        Assert.Equal(2, result.Spawner.PlanetTypes[0].SubBiomeFiles.Count);
        Assert.Equal(["Lush", "Barren"], result.Spawner.ValidStartPlanets);
    }

    [Fact]
    public void A_later_biomefilenames_file_changes_the_weight_and_keeps_the_purple_system_weight()
    {
        // preserve the purple-system weight across merges so the result can be exported.
        using var temporary = new TemporaryFolder();
        string importFolder = temporary.File("_BIOMES Xmls Folder Goes Here");
        WriteBiomeFileNames(Path.Combine(importFolder, "BIOMES"), weight: "1.000000", purpleSystemWeight: "0.250000");
        WriteBiomeFileNames(Path.Combine(importFolder, "2BIOMES"), weight: "0.500000", purpleSystemWeight: "0.900000");

        ImportResult result = Import(importFolder);

        // reverse alphabetical order gives the numbered root the final weight.
        SubBiomeFileOption option = Assert.Single(Assert.Single(result.Spawner.PlanetTypes).SubBiomeFiles);
        Assert.Equal(new SubBiomeFileOption("METADATA/SIMULATION/SOLARSYSTEM/BIOMES/LUSH/LUSHBIOME.MXML", 0.5, "HighQuality", 0.25), option);
    }

    [Theory]
    [InlineData("barrenobjectsfull", "Barrenobjectsfull")]
    [InlineData("lush2objects", "Lush2Objects")] // like python's str.title()
    [InlineData("BIOMES", "Biomes")]
    [InlineData("hq_trees-v2", "Hq_Trees-V2")]
    public void Biome_name_parts_are_title_case_like_the_Python_app(string part, string expected)
    {
        Assert.Equal(expected, PythonText.Title(part));
    }

    [Theory]
    [InlineData("2BIOMES", "BIOMES")]
    [InlineData("BIOMES3", "BIOMES")]
    [InlineData("2CUSTOMBIOMES", "CUSTOMBIOMES")]
    [InlineData("biomes", "biomes")]
    [InlineData("MYBIOMES", "MYBIOMES")]
    public void Numbered_biomes_folders_count_as_one(string folder, string expected)
    {
        Assert.Equal(expected, ImportPaths.MergeNumberedBiomesFolder(folder));
    }

    private static ImportResult Import(string folder) =>
        BiomeFolderImport.Import(folder, ImportGameVersion.BeforeNext, cancellation: TestContext.Current.CancellationToken);

    private static void CopyFolder(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (string file in Directory.GetFiles(from))
        {
            File.Copy(file, Path.Combine(to, Path.GetFileName(file)));
        }
        foreach (string folder in Directory.GetDirectories(from))
        {
            CopyFolder(folder, Path.Combine(to, Path.GetFileName(folder)));
        }
    }

    private static void WriteBiomeFileNames(string folder, string weight, string purpleSystemWeight)
    {
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "biomefilenames.MXML"), $"""
            <?xml version="1.0" encoding="utf-8"?>
            <Data template="cGcBiomeFileList">
              <Property name="BiomeFiles">
                <Property name="Lush" value="GcBiomeFileListOptions">
                  <Property name="FileOptions">
                    <Property name="FileOptions" value="GcBiomeFileListOption" _index="0">
                      <Property name="SubType" value="GcBiomeSubType">
                        <Property name="BiomeSubType" value="HighQuality" />
                      </Property>
                      <Property name="Filename" value="METADATA/SIMULATION/SOLARSYSTEM/BIOMES/LUSH/LUSHBIOME.MXML" />
                      <Property name="Weight" value="{weight}" />
                      <Property name="PurpleSystemWeight" value="{purpleSystemWeight}" />
                    </Property>
                  </Property>
                </Property>
              </Property>
            </Data>
            """);
    }
}
