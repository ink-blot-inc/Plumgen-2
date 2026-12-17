using System.Security.Cryptography;
using System.Text.Json;
using Plumgen.Core.Biomes;
using Plumgen.GameFiles.Import;
using Plumgen.GameFiles.Templates;

namespace Plumgen.GameFiles.Tests.Templates;

/// <summary>verifies each generated template against the sha-256 digest of the reference csv.</summary>
public class BiomeTemplateMakerTests
{
    private static readonly string TestMod = RepoFiles.PathOf("tests", "Fixtures", "_BIOMES Xmls Folder Goes Here");
    private static readonly string BeforeNextMod = TestData.PathOf("Import", "BeforeNext", "_BIOMES Xmls Folder Goes Here");

    // every vanilla biome file of the current game (the folder's only subfolder is biomes: like an import folder)
    private static readonly string Vanilla = Path.Combine(RepoFiles.Vanilla, "metadata", "simulation", "solarsystem");

    public static TheoryData<string, string, ImportGameVersion> PythonResults => new()
    {
        { "test-mod-worlds-part-2", TestMod, ImportGameVersion.WorldsPart2OrLater },
        { "test-mod-next-to-worlds-part-1", TestMod, ImportGameVersion.NextToWorldsPart1 },
        { "before-next", BeforeNextMod, ImportGameVersion.BeforeNext },
        { "vanilla-worlds-part-2", Vanilla, ImportGameVersion.WorldsPart2OrLater },
        { "vanilla-next-to-worlds-part-1", Vanilla, ImportGameVersion.NextToWorldsPart1 },
    };

    [Theory]
    [MemberData(nameof(PythonResults))]
    public void Makes_the_same_template_as_the_Python_app(string name, string folder, ImportGameVersion version)
    {
        if (folder == Vanilla)
        {
            RepoFiles.RequireGameFiles();
        }
        using JsonDocument expected = JsonDocument.Parse(File.ReadAllText(TestData.PathOf("Templates", "expected.json")));
        JsonElement python = expected.RootElement.GetProperty(name);
        using var temporary = new TemporaryFolder();
        string csv = temporary.File(BiomeTemplateMaker.FileName(name));

        int props = BiomeTemplateMaker.Make(folder, version, csv, cancellation: TestContext.Current.CancellationToken);

        Assert.Equal(python.GetProperty("rows").GetInt32(), props);
        Assert.Equal(python.GetProperty("sha256").GetString(), Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(csv)))[..16]);
    }

    [Fact]
    public void The_template_it_makes_can_be_used()
    {
        using var temporary = new TemporaryFolder();
        string csv = temporary.File("Mine-unsorted.csv");
        BiomeTemplateMaker.Make(TestMod, ImportGameVersion.WorldsPart2OrLater, csv, cancellation: TestContext.Current.CancellationToken);

        BiomeTemplate template = BiomeTemplateFile.Load(csv);

        Assert.Equal(70, template.Props.Count);
        Assert.Contains(template.Props, prop => prop.TemplateCategory == PropCategory.DetailObjects);
    }

    [Fact]
    public void Reports_each_file_and_replaces_an_older_template()
    {
        using var temporary = new TemporaryFolder();
        string csv = temporary.File("Mine-unsorted.csv");
        File.WriteAllText(csv, "old");
        var reports = new List<WorkProgress>();

        BiomeTemplateMaker.Make(TestMod, ImportGameVersion.WorldsPart2OrLater, csv, new SynchronousProgress<WorkProgress>(reports.Add),
            TestContext.Current.CancellationToken);

        Assert.StartsWith("Type,Filename,Placement,", File.ReadAllText(csv), StringComparison.Ordinal);
        Assert.Equal(4, reports.Count); // biomefilenames and the 3 barren files
        Assert.All(reports, r => Assert.Equal(4, r.Total));
    }

    [Fact]
    public void A_broken_file_stops_it_and_keeps_the_older_template()
    {
        using var temporary = new TemporaryFolder();
        string mod = Directory.CreateDirectory(temporary.File(Path.Combine("import", "BIOMES"))).FullName;
        File.WriteAllText(Path.Combine(mod, "broken.MXML"), "<Data><Property name=\"Objects\" value=\"GcObjectSpawnData\">");
        string csv = temporary.File("Mine-unsorted.csv");
        File.WriteAllText(csv, "old");

        var error = Assert.Throws<FormatException>(() => BiomeTemplateMaker.Make(temporary.File("import"), ImportGameVersion.WorldsPart2OrLater, csv,
            cancellation: TestContext.Current.CancellationToken));

        Assert.Contains("broken.MXML", error.Message, StringComparison.Ordinal);
        Assert.Equal("old", File.ReadAllText(csv));
    }

    [Theory]
    [InlineData("1.0", "1")]
    [InlineData("0.50", "0.5")]
    [InlineData("-0.0", "0")]
    [InlineData(" 2 ", "2")]
    [InlineData("1e-05", "1e-05")]
    [InlineData("0.00001", "1e-05")]
    [InlineData("1e16", "10000000000000000")]
    [InlineData("1_000.5", "1000.5")]
    [InlineData("INF", "inf")]
    [InlineData("-Infinity", "-inf")]
    [InlineData("nan", "nan")]
    [InlineData("1e400", "inf")]
    [InlineData("TRUE", "TRUE")]
    [InlineData("1__0", "1__0")]
    [InlineData("", "")]
    [InlineData("MODELS/A.SCENE.MBIN", "MODELS/A.SCENE.MBIN")]
    public void Numbers_are_written_like_the_Python_app_writes_them(string value, string written)
    {
        // format whole numbers as integers and preserve nonnumeric fields.
        Assert.Equal(written, BiomeTemplateMaker.ShortNumber(value));
    }

    [Theory]
    [InlineData("My_Lush_Template", true)]
    [InlineData("lush2", true)]
    [InlineData("", false)]
    [InlineData("My Template", false)]
    [InlineData("../x", false)]
    [InlineData("x.csv", false)]
    public void A_template_name_is_letters_digits_and_underscores(string name, bool valid)
    {
        Assert.Equal(valid, BiomeTemplateMaker.IsValidName(name));
    }

    // progress<t> would report later, on another thread
    private sealed class SynchronousProgress<T>(Action<T> report) : IProgress<T>
    {
        public void Report(T value) => report(value);
    }
}
