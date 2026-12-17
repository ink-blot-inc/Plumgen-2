using System.Security.Cryptography;
using System.Text.Json;
using Plumgen.GameFiles.Export.HqTrees;
using Plumgen.GameFiles.MbinCompiler;
using Plumgen.GameFiles.Paks;

namespace Plumgen.GameFiles.Tests.Export;

/// <summary>checks tree variant files and the accompanying report against the original exporter.</summary>
public class HqTreeModelsTests
{
    private static readonly string Input = TestData.PathOf("HqTrees", "input");

    [Fact]
    public async Task The_trees_and_report_are_the_Python_apps()
    {
        JsonElement expected = JsonDocument.Parse(File.ReadAllText(TestData.PathOf("HqTrees", "expected-hqtrees.json"))).RootElement;
        using var folder = new TemporaryFolder();

        HqTreesResult result = await HqTreeModels.MakeAsync(new DecompiledGameFiles(Input), folder.Path, cancellation: TestContext.Current.CancellationToken);

        Assert.Equal(expected.GetProperty("report").EnumerateArray().Select(e => e.GetString()), result.Report);
        Assert.Equal(expected.GetProperty("problems").EnumerateArray().Select(e => e.GetString()), result.Problems);
        Dictionary<string, string> written = Directory.EnumerateFiles(folder.Path, "*", SearchOption.AllDirectories)
            .ToDictionary(path => Path.GetRelativePath(folder.Path, path).Replace('\\', '/'), Fingerprint);
        Dictionary<string, string> python = expected.GetProperty("files").EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetString()!);
        Assert.Equal(python.Keys.Order(StringComparer.Ordinal), written.Keys.Order(StringComparer.Ordinal));
        Assert.All(python, file => Assert.True(file.Value == written[file.Key], $"{file.Key} differs from the Python app's"));
    }

    [Fact]
    public async Task From_the_games_paks_the_trees_are_the_same_and_missing_textures_are_reported()
    {
        JsonElement expected = JsonDocument.Parse(File.ReadAllText(TestData.PathOf("HqTrees", "expected-hqtrees.json"))).RootElement;
        using var folder = new TemporaryFolder();
        string pcbanks = Path.Combine(folder.Path, "PCBANKS");
        Directory.CreateDirectory(pcbanks);
        File.Copy(TestData.PathOf("HqTrees", "hqtrees.pak"), Path.Combine(pcbanks, "hqtrees.pak"));
        var mbinCompiler = new RenamingMbinCompiler();
        var game = new DecompiledGameFiles(Path.Combine(folder.Path, "work", "_vanilla"), GamePaks.Read(pcbanks), mbinCompiler);

        HqTreesResult result = await HqTreeModels.MakeAsync(game, Path.Combine(folder.Path, "out"), cancellation: TestContext.Current.CancellationToken);

        // the same report, with the prism look's textures missing from this "game"
        string[] python = expected.GetProperty("report").EnumerateArray().Select(e => e.GetString()!).ToArray();
        string missing = "WARNING, textures used by LOOKS aren't in the game (anymore?), trees will look broken: " +
                         "TEXTURES/PLANETS/BIOMES/CAVE/MEDIUMPROP/MEDIUMGLOWPLANT.BASE.NORMAL.DDS, " +
                         "TEXTURES/PLANETS/BIOMES/FLORAL/MEDIUMCREATURE/PROCGLOWGRADIENT.BASE.DDS, " +
                         "TEXTURES/PLANETS/BIOMES/FLORAL/MEDIUMCREATURE/PROCGLOWGRADIENT.BASE.MASKS.DDS";
        Assert.Equal([.. python[..^1], missing, python[^1]], result.Report);
        // the hq trees folder first, then what it points at elsewhere (the shared scene with its descriptor, a material)
        Assert.Equal(2, mbinCompiler.Runs);
        string output = Path.Combine(folder.Path, "out");
        Dictionary<string, string> written = Directory.EnumerateFiles(output, "*", SearchOption.AllDirectories)
            .ToDictionary(path => Path.GetRelativePath(output, path).Replace('\\', '/'), Fingerprint);
        Assert.All(expected.GetProperty("files").EnumerateObject(), file => Assert.Equal(file.Value.GetString(), written[file.Name]));
        Assert.Equal(expected.GetProperty("files").EnumerateObject().Count(), written.Count);
    }

    [Fact]
    public async Task Without_the_HQ_tree_the_trees_arent_made()
    {
        using var folder = new TemporaryFolder();
        string input = Path.Combine(folder.Path, "input");
        Directory.CreateDirectory(input);

        var error = await Assert.ThrowsAsync<GameFilesException>(() =>
            HqTreeModels.MakeAsync(new DecompiledGameFiles(input), Path.Combine(folder.Path, "out"), cancellation: TestContext.Current.CancellationToken));
        Assert.Contains("hqtreeref.scene.mbin", error.Message, StringComparison.Ordinal);
    }

    /// <summary>stands in for mbincompiler: the test pak's ".mbin" files are mxml already, so it only renames them.</summary>
    private sealed class RenamingMbinCompiler : IMbinCompiler
    {
        public int Runs { get; private set; }

        public string LogFile => "fake.log";

        public Task<DotNetCheck> CheckDotNetAsync(CancellationToken cancellation = default) => Task.FromResult(DotNetCheck.Fine);

        public Task<int> ConvertAsync(IReadOnlyList<string> folders, IProgress<WorkProgress>? progress = null, CancellationToken cancellation = default)
        {
            Runs++;
            foreach (string mbin in folders.SelectMany(f => Directory.EnumerateFiles(f, "*.mbin", SearchOption.AllDirectories)).ToList())
            {
                File.Move(mbin, mbin[..^".mbin".Length] + ".MXML");
            }
            return Task.FromResult(0);
        }
    }

    private static string Fingerprint(string path) => Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(path)))[..16];
}
