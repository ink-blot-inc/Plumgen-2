using System.Text.Json;
using Plumgen.Core.Biomes;
using Plumgen.Core.Common;
using Plumgen.GameFiles.Import;
using Plumgen.GameFiles.Presets;
using Plumgen.GameFiles.Spawner;

namespace Plumgen.GameFiles.Tests.Import;

/// <summary>compares imported biomes and planet settings with fixtures from the original importer.</summary>
public class BiomeFolderImportTests
{
    private static readonly string TestMod = RepoFiles.PathOf("tests", "Fixtures", "_BIOMES Xmls Folder Goes Here");
    private static readonly string BeforeNextMod = TestData.PathOf("Import", "BeforeNext", "_BIOMES Xmls Folder Goes Here");

    public static TheoryData<string, ImportGameVersion, string> PythonResults => new()
    {
        { TestMod, ImportGameVersion.WorldsPart2OrLater, "expected-worlds-part-2.json" },
        { TestMod, ImportGameVersion.NextToWorldsPart1, "expected-next-to-worlds-part-1.json" },
        { BeforeNextMod, ImportGameVersion.BeforeNext, "expected-before-next.json" },
    };

    [Theory]
    [MemberData(nameof(PythonResults))]
    public void Imports_the_same_biomes_as_the_Python_app(string folder, ImportGameVersion version, string expectedFile)
    {
        using JsonDocument expected = JsonDocument.Parse(File.ReadAllText(TestData.PathOf("Import", expectedFile)));

        ImportResult result = Import(folder, version);

        // match by name because filesystem enumeration order varies across platforms.
        JsonElement[] expectedBiomes = expected.RootElement.GetProperty("biomes").EnumerateArray().ToArray();
        Assert.Equal(
            expectedBiomes.Select(b => b.GetProperty("name").GetString()).Order(StringComparer.Ordinal),
            result.Biomes.Select(b => b.Name).Order(StringComparer.Ordinal));
        foreach (JsonElement expectedBiome in expectedBiomes)
        {
            Biome biome = result.Biomes.Single(b => b.Name == expectedBiome.GetProperty("name").GetString());
            foreach (PropCategory category in Enum.GetValues<PropCategory>())
            {
                Prop[] expectedProps = expectedBiome.GetProperty(category.ToString()).EnumerateArray().Select(PythonProp).ToArray();
                Assert.Equal(expectedProps, biome.PropsIn(category));
            }
        }
    }

    [Theory]
    [MemberData(nameof(PythonResults))]
    public void Imports_the_same_planet_settings_as_the_Python_app(string folder, ImportGameVersion version, string expectedFile)
    {
        using JsonDocument expected = JsonDocument.Parse(File.ReadAllText(TestData.PathOf("Import", expectedFile)));
        using var temporary = new TemporaryFolder();
        string saved = temporary.File("spawner.json");

        SpawnerSettingsFile.Save(Import(folder, version).Spawner, saved);

        // compare serialized planet settings to expose individual field differences.
        Assert.Equal(Indented(expected.RootElement.GetProperty("spawner")), Indented(JsonDocument.Parse(File.ReadAllText(saved)).RootElement));
    }

    [Fact]
    public void Reports_progress_for_every_file()
    {
        // reported from several threads at once: the files are read in parallel
        var reports = new System.Collections.Concurrent.ConcurrentQueue<ImportProgress>();

        BiomeFolderImport.Import(TestMod, ImportGameVersion.WorldsPart2OrLater, new SynchronousProgress(reports.Enqueue),
            TestContext.Current.CancellationToken);

        // 3 biome files (each read once) and 1 biomefilenames file; the counts in any order
        Assert.Equal(Enumerable.Range(1, 4), reports.Select(r => r.Done).Order());
        Assert.All(reports, r => Assert.Equal(4, r.Total));
        Assert.Contains(reports, r => r.Description == "Reading: _BIOMES Xmls Folder Goes Here/BIOMES/barren/barrenobjectsfull.MXML");
    }

    [Fact]
    public void A_broken_file_stops_the_import_with_a_clear_error_about_the_first_one()
    {
        using var folder = new TemporaryFolder();
        string biomes = Path.Combine(folder.Path, "BIOMES", "barren");
        Directory.CreateDirectory(biomes);
        foreach (string file in Directory.GetFiles(Path.Combine(TestMod, "BIOMES", "barren")))
        {
            File.Copy(file, Path.Combine(biomes, Path.GetFileName(file)));
        }
        // two broken files: read in parallel, either may fail first, but the error is about the first in order
        File.WriteAllText(Path.Combine(biomes, "a_broken.MXML"), "<Data template=\"GcExternalObjectList\"><Property value=\"GcObjectSpawnData\"");
        File.WriteAllText(Path.Combine(biomes, "z_broken.MXML"), "<Data template=\"GcExternalObjectList\"><Property value=\"GcObjectSpawnData\"");

        FormatException error = Assert.Throws<FormatException>(() => Import(folder.Path, ImportGameVersion.WorldsPart2OrLater));

        Assert.StartsWith("a_broken.MXML isn't valid XML", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Rejects_document_types_in_imported_files()
    {
        using var folder = new TemporaryFolder();
        string biomes = Directory.CreateDirectory(Path.Combine(folder.Path, "BIOMES")).FullName;
        File.WriteAllText(Path.Combine(biomes, "objects.MXML"), "<!DOCTYPE Data><Data><Property value=\"GcObjectSpawnData\" /></Data>");

        FormatException error = Assert.Throws<FormatException>(() => Import(folder.Path, ImportGameVersion.WorldsPart2OrLater));
        Assert.IsType<System.Xml.XmlException>(error.InnerException);
    }

    [Fact]
    public void Can_be_cancelled()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        Assert.Throws<OperationCanceledException>(() =>
            BiomeFolderImport.Import(TestMod, ImportGameVersion.WorldsPart2OrLater, cancellation: cancellation.Token));
    }

    // xunit's token: stops a long import when the test run is stopped
    private static ImportResult Import(string folder, ImportGameVersion version) =>
        BiomeFolderImport.Import(folder, version, cancellation: TestContext.Current.CancellationToken);

    // supply the default instanced type for legacy props that omit it from the 25 reference fields.
    private static Prop PythonProp(JsonElement values)
    {
        string[] texts = values.EnumerateArray().Select(v => v.GetString() ?? "Instanced").ToArray();
        return PropValueList.ToProp(texts, ValueList<Prop>.Empty);
    }

    private static string Indented(JsonElement json) =>
        JsonSerializer.Serialize(json, new JsonSerializerOptions { WriteIndented = true });

    // iprogress that reports right away on the same thread (the built-in progress<t> posts to another thread)
    private sealed class SynchronousProgress(Action<ImportProgress> report) : IProgress<ImportProgress>
    {
        public void Report(ImportProgress value) => report(value);
    }
}
