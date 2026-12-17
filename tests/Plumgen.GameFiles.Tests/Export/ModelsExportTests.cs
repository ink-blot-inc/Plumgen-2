using System.Security.Cryptography;
using System.Text.Json;
using Plumgen.GameFiles.Export;

namespace Plumgen.GameFiles.Tests.Export;

/// <summary>compares updated model files byte for byte with the reference export.</summary>
public class ModelsExportTests
{
    private static readonly string Vanilla = RepoFiles.Vanilla;

    [Fact]
    public void The_updated_models_are_byte_for_byte_the_Python_apps()
    {
        RepoFiles.RequireGameFiles();
        using var folder = new TemporaryFolder();
        var export = new ModelsExport(Vanilla);

        IReadOnlyList<string> sceneProblems = export.WriteUpdatedScenes(folder.Path);
        StationPartsResult stationParts = export.WriteStationParts(folder.Path);

        Assert.Empty(sceneProblems);
        Assert.Empty(stationParts.Problems);
        Assert.Equal(ModelsExport.StationParts.Count, stationParts.Report.Count);
        Dictionary<string, string> written = Directory.EnumerateFiles(folder.Path, "*", SearchOption.AllDirectories)
            .ToDictionary(path => Path.GetRelativePath(folder.Path, path).Replace('\\', '/'), Fingerprint);
        Dictionary<string, string> python = JsonDocument.Parse(File.ReadAllText(TestData.PathOf("Export", "expected-models.json")))
            .RootElement.EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetString()!);
        Assert.Equal(python.Keys.Order(), written.Keys.Order());
        Assert.All(python, file => Assert.True(file.Value == written[file.Key], $"{file.Key} differs from the Python app's"));
    }

    [Fact]
    public void A_station_part_the_game_no_longer_has_is_reported()
    {
        using var vanilla = new TemporaryFolder();
        using var output = new TemporaryFolder();

        StationPartsResult result = new ModelsExport(vanilla.Path).WriteStationParts(output.Path);

        Assert.Equal(ModelsExport.StationParts.Count, result.Problems.Count);
        Assert.All(result.Problems, problem => Assert.Contains("isn't in the game files", problem, StringComparison.Ordinal));
        Assert.Empty(Directory.EnumerateFiles(output.Path, "*", SearchOption.AllDirectories));
    }

    private static string Fingerprint(string path) => Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(path)))[..16];
}
