using System.Text;
using Plumgen.App.BuildBiomes;
using Plumgen.App.Export;
using Plumgen.GameFiles;
using Plumgen.GameFiles.Import;
using Plumgen.GameFiles.MbinCompiler;
using Plumgen.GameFiles.Settings;
using Plumgen.GameFiles.Tests;
using Plumgen.GameFiles.Templates;

namespace Plumgen.App.Tests.Export;

public class LibMbinIntegrationTests
{
    private const string Example = """
        <Data template="cGcExternalObjectList">
          <Property name="Objects" value="GcEnvironmentSpawnData">
            <Property name="DistantObjects">
              <Property name="DistantObjects" value="GcObjectSpawnData" _index="0">
                <Property name="Resource" value="GcResourceElement">
                  <Property name="Filename" value="MODELS/TREE.SCENE.MBIN" />
                </Property>
              </Property>
            </Property>
          </Property>
        </Data>
        """;

    [Fact]
    public async Task Offline_first_use_compiles_and_imports_biomes_even_with_legacy_settings()
    {
        using var folder = new TemporaryFolder();
        var settings = new UserSettings { DisableCompilerUpdateChecks = true, MbinCompilerVersion = "v7.10.0-pre1" };
        var services = ExportServices.Real();
        var compiler = Assert.IsType<LibMbin>(services.InstalledCompiler(new AppFolders(folder.Path), settings));
        Assert.Equal(LibMbin.Bundled, compiler.Version);
        string original = folder.File("Source File.MXML");
        File.WriteAllText(original, Example);
        var ct = TestContext.Current.CancellationToken;
        Assert.Equal(0, await compiler.ConvertAsync([folder.Path], cancellation: ct));
        byte[] compiled = File.ReadAllBytes(folder.File("Source File.MBIN"));
        Assert.True(compiled.Length > 32);
        Assert.Equal(Example, File.ReadAllText(original));
        // a different compiler stamp with an identical schema needs no download.
        compiled[25] = 10;
        string imports = folder.File("Imports");
        string binary = Path.Combine(imports, "BIOMES", "Trees.MBIN");
        Directory.CreateDirectory(Path.GetDirectoryName(binary)!);
        File.WriteAllBytes(binary, compiled);
        string temporary;
        using (var source = await BiomeImportSource.PrepareAsync(imports, "", services.Updates, _ => throw new InvalidOperationException(), cancellation: ct))
        {
            temporary = source.Folder;
            var result = BiomeFolderImport.Import(temporary, ImportGameVersion.WorldsPart2OrLater, cancellation: ct);
            var biome = Assert.Single(result.Biomes);
            Assert.Equal("Biomes/Trees", biome.Name);
            Assert.Empty(Directory.EnumerateFiles(temporary, "*.MBIN", SearchOption.AllDirectories));
            string csv = folder.File("template.csv");
            Assert.Equal(1, BiomeTemplateMaker.Make(temporary, ImportGameVersion.WorldsPart2OrLater, csv, cancellation: ct));
            Assert.Contains("MODELS/TREE.SCENE.MBIN", File.ReadAllText(csv));
            Assert.Equal("MODELS/TREE.SCENE.MBIN", Assert.Single(biome.DistantObjects).ModelPath);
        }
        Assert.False(Directory.Exists(temporary));
        Assert.Equal(compiled, File.ReadAllBytes(binary));
        Assert.False(File.Exists(Path.ChangeExtension(binary, ".MXML")));

        using var packed = new TemporaryFolder();
        File.WriteAllBytes(packed.File("mod.pak"), Pak("MyMod/METADATA/SIMULATION/SOLARSYSTEM/BIOMES/Trees.MBIN", compiled));
        using var unpacked = await BiomeImportSource.PrepareAsync(packed.Path, "", services.Updates,
            _ => throw new InvalidOperationException(), cancellation: ct);
        var imported = BiomeFolderImport.Import(unpacked.Folder, ImportGameVersion.WorldsPart2OrLater, cancellation: ct);
        Assert.Single(Assert.Single(imported.Biomes).DistantObjects);
        var bulk = unpacked.ImportMod("mod.pak", ImportGameVersion.WorldsPart2OrLater);
        Assert.Equal("MODELS/TREE.SCENE.MBIN", Assert.Single(Assert.Single(bulk.Biomes).DistantObjects).ModelPath);
    }

    [Fact]
    public async Task Invalid_data_does_not_create_an_output()
    {
        using var folder = new TemporaryFolder();
        File.WriteAllText(folder.File("broken.MBIN"), "invalid header");
        var compiler = new LibMbin(LibMbin.Bundled, folder.File("log"));
        Assert.Equal(1, await compiler.ConvertAsync([folder.Path], cancellation: TestContext.Current.CancellationToken));
        Assert.False(File.Exists(folder.File("broken.MXML")));
    }

    [Fact]
    public async Task An_unknown_format_never_triggers_a_download()
    {
        using var folder = new TemporaryFolder();
        File.WriteAllBytes(folder.File("old.MBIN"), Convert.FromHexString("CCCCCCCCCCCCCCCCE40C04006F24E5A50102030405060708062D000100000000"));
        await Assert.ThrowsAsync<InvalidDataException>(() => BiomeImportSource.PrepareAsync(folder.Path, "", ExportServices.Real().Updates,
            _ => throw new InvalidOperationException(), cancellation: TestContext.Current.CancellationToken));
        Assert.Single(Directory.GetFiles(folder.Path));
    }

    [Fact]
    public async Task A_pak_import_selects_only_biome_entries_and_preserves_the_archive()
    {
        using var folder = new TemporaryFolder();
        string archive = folder.File("Trees.pak");
        File.WriteAllBytes(archive, Pak("metadata/simulation/solarsystem/biomes/woods/test.MXML"));
        using var source = await BiomeImportSource.PrepareAsync(folder.Path, "", ExportServices.Real().Updates,
            _ => throw new InvalidOperationException(), cancellation: TestContext.Current.CancellationToken);
        string file = Assert.Single(BiomeFolderImport.ListFiles(source.Folder));
        Assert.Equal(Path.Combine(source.Folder, "BIOMES", "woods", "test.MXML"), file);
        Assert.Equal(Example, File.ReadAllText(file));
        Assert.Equal(archive, Assert.Single(Directory.GetFiles(folder.Path)));
    }

    [Fact]
    public async Task One_review_covers_wrapped_and_custom_paks_alongside_folders()
    {
        using var folder = new TemporaryFolder();
        byte[] xml = File.ReadAllBytes(RepoFiles.PathOf("tests", "Fixtures", "_BIOMES Xmls Folder Goes Here",
            "BIOMES", "barren", "barrenobjectslow.MXML"));
        File.WriteAllBytes(folder.File("woods.pak"), Pak("MyMod/METADATA/SIMULATION/SOLARSYSTEM/BIOMES/woods/test.MXML", xml));
        File.WriteAllBytes(folder.File("custom.pak"), Pak("Plants/Trees.MXML", xml));
        File.WriteAllBytes(folder.File("broken.pak"), [1, 2, 3]);
        File.WriteAllBytes(folder.File("unused.pak"), Pak("BIOMES/no.MBIN", [1, 2]));
        Directory.CreateDirectory(folder.File("BIOMES"));
        File.WriteAllBytes(folder.File("BIOMES/rocks.MXML"), xml);
        var plan = ImportPlan.Scan(folder.Path, TestContext.Current.CancellationToken);
        Assert.True(plan.NeedsReview);
        var review = new ImportReviewViewModel(plan);
        Assert.Equal(5, review.Mods.Count);
        Assert.Equal(3, review.Count);
        Assert.Equal("custom.pak", review.Current.Mod.Name);
        Assert.Single(review.Rows).Checked = true;
        review.Current = review.Mods.Single(m => m.Mod.Name == "unused.pak");
        review.ClearShownCommand.Execute(null);
        Assert.Contains(review.Mods, m => m.Mod.Name == "broken.pak" && !m.Readable);

        using var source = await BiomeImportSource.PrepareAsync(plan, "", ExportServices.Real().Updates,
            _ => throw new InvalidOperationException(), cancellation: TestContext.Current.CancellationToken);
        Assert.Equal(3, BiomeFolderImport.ListFiles(source.Folder).Count);
        const ImportGameVersion version = ImportGameVersion.WorldsPart2OrLater;
        Assert.Equal("Biomes/Woods/Test", Assert.Single(source.ImportMod("woods.pak", version).Biomes).Name);
        Assert.Equal("Biomes/Plants/Trees", Assert.Single(source.ImportMod("custom.pak", version).Biomes).Name);
        Assert.Equal("Biomes/Rocks", Assert.Single(source.ImportMod("BIOMES", version).Biomes).Name);
    }

    [Fact]
    public async Task Nested_archives_are_grouped_with_their_mod_and_leave_no_archive_names_in_biome_paths()
    {
        using var folder = new TemporaryFolder();
        Directory.CreateDirectory(folder.File("Bundle"));
        File.WriteAllBytes(folder.File("Bundle/trees.pak"), Pak("MyMod/BIOMES/Lush/trees.MXML"));
        File.WriteAllBytes(folder.File("Bundle/rocks.pak"), Pak("Custom/rocks.MXML"));
        var ct = TestContext.Current.CancellationToken;
        var plan = ImportPlan.Scan(folder.Path, ct);
        var review = new ImportReviewViewModel(plan);
        Assert.Equal("Bundle", Assert.Single(review.Mods).Mod.Name);
        Assert.Equal(1, review.Count);
        review.SelectShownCommand.Execute(null);
        using var source = await BiomeImportSource.PrepareAsync(plan, "", ExportServices.Real().Updates,
            _ => throw new InvalidOperationException(), cancellation: ct);
        var files = BiomeFolderImport.ListFiles(source.Folder);
        Assert.Equal(2, files.Count);
        Assert.Contains(files, f => f.EndsWith("Lush/trees.MXML".Replace('/', Path.DirectorySeparatorChar), StringComparison.Ordinal));
        Assert.DoesNotContain(files, f => f.Contains(".pak", StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData("Wrapper/../BIOMES/trees.MXML")]
    [InlineData("BIOMES/../outside.MXML")]
    [InlineData("BIOMES/C:/bad.MBIN")]
    [InlineData("BIOMES/CON.mxml")]
    [InlineData("OTHER/unrelated.MBIN")]
    public async Task Unsafe_or_unrelated_archives_are_rejected(string entry)
    {
        using var folder = new TemporaryFolder();
        File.WriteAllBytes(folder.File("test.pak"), Pak(entry));
        await Assert.ThrowsAsync<InvalidDataException>(() => BiomeImportSource.PrepareAsync(folder.Path, "", ExportServices.Real().Updates,
            _ => throw new InvalidOperationException(), cancellation: TestContext.Current.CancellationToken));
    }

    private static byte[] Pak(string entry, byte[]? binary = null)
    {
        byte[] names = Encoding.UTF8.GetBytes(entry + "\r\nTools/libMBIN.dll\r\n");
        byte[] data = binary ?? Encoding.UTF8.GetBytes(Example);
        const int offset = 0x30 + 3 * 0x20;
        byte[] archive = new byte[offset + names.Length + data.Length];
        "HGPAK"u8.CopyTo(archive);
        archive[0x10] = 3;
        BitConverter.GetBytes((long)offset).CopyTo(archive, 0x40);
        BitConverter.GetBytes((long)names.Length).CopyTo(archive, 0x48);
        BitConverter.GetBytes((long)offset + names.Length).CopyTo(archive, 0x60);
        BitConverter.GetBytes((long)data.Length).CopyTo(archive, 0x68);
        names.CopyTo(archive, offset);
        data.CopyTo(archive, offset + names.Length);
        return archive;
    }
}
