using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Plumgen.App.Export;
using Plumgen.App.Shell;
using Plumgen.Core;
using Plumgen.GameFiles;
using Plumgen.GameFiles.MbinCompiler;
using Plumgen.GameFiles.Tests;

namespace Plumgen.App.Tests.PythonParity;

/// <summary>
/// replays the plumgen 1 export scenario with seed 12345 and compares output paths and hashes. this catches changes to
/// options passed between steps, including missing or unexpected files.
/// </summary>
public sealed class PythonExportScenarioTests
{
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Import_auto_place_and_export_preserve_the_original_source_and_spawner_files(bool realCompiler)
    {
        RepoFiles.RequireGameFiles();
        using var userFiles = new TemporaryFolder();
        // use the same extracted game data as the reference run.
        var folders = new AppFolders(userFiles.Path);
        CopyFolder(RepoFiles.Vanilla, folders.ExtractedMxmls);
        CopyFolder(RepoFiles.PathOf("tests", "Fixtures", "_BIOMES Xmls Folder Goes Here"), folders.BiomesToImport);
        const string Version = "v7.04.1";
        Directory.CreateDirectory(folders.Tools);
        File.WriteAllText(folders.CompilerLibrary(Version), "");
        var settings = SettingsStore.InMemory();
        settings.Settings.MbinCompilerVersion = Version;
        var compiler = new DoNothingMbinCompiler();
        var services = realCompiler ? new ExportServices { Updates = new MbinCompilerUpdates(new HttpClient(new Offline())) } : new ExportServices { MbinCompiler = (_, _) => compiler, Updates = new MbinCompilerUpdates(new HttpClient(new Offline())) };
        var dialogs = new FakeDialogs();
        var project = new Project();
        var app = new MainWindowViewModel(project, folders, new StatusBarViewModel(), dialogs, settings, services);

        // import the current format and skip optional validation to preserve the input values.
        await app.BuildBiomes.ImportCommand.ExecuteAsync(null);
        app.BuildBiomes.Validation.ValidateOnNext = false;
        // step 2: '★ auto-place'
        app.SelectedStepIndex = 1;
        RunUntil(() => app.SelectedStepIndex == 1);
        app.PlaceOnPlanets.AutoPlaceCommand.Execute(null);
        // use the reference folder names and export updated models without custom trees.
        app.SelectedStepIndex = 2;
        RunUntil(() => app.SelectedStepIndex == 2);
        app.Export.Author = "Tester";
        app.Export.BiomesName = "Export Test";
        app.Export.SpawnerName = "Export Test Spawner";
        app.Export.UpdatedModels = true;
        Assert.False(app.Export.CustomHqTrees);
        // match the reference seed for randomized far-grass colours.
        app.BuildBiomes.Random.Seed(12345);
        // continue offline and leave the export folder closed.
        dialogs.Answer(0).Answer(1);

        Assert.True(await app.Export.ExportAsync(), string.Join("\n", dialogs.Asked.Select(q => $"{q.Title}: {q.Message}")));

        Dictionary<string, string> expected = ExpectedFiles();
        string root = app.Export.ResultFolder!;
        // the old installation folder repeated each compiled model and biome as editable text.
        string[] duplicates = expected.Keys.Where(path => path.StartsWith("Ready to Install/", StringComparison.Ordinal)
            && path.EndsWith(".MXML", StringComparison.OrdinalIgnoreCase)).ToArray();
        Assert.NotEmpty(duplicates);
        foreach (string duplicate in duplicates)
        {
            string source = duplicate.Replace("Ready to Install/", "Source Files/", StringComparison.Ordinal);
            Assert.Equal(expected[source], expected[duplicate]);
            expected.Remove(duplicate);
        }
        if (realCompiler)
        {
            string[] binaries = Directory.GetFiles(root, "*.MBIN", SearchOption.AllDirectories);
            Assert.Equal(duplicates.Select(path => Path.ChangeExtension(path, ".MBIN")).Order(StringComparer.Ordinal),
                binaries.Select(path => Path.GetRelativePath(root, path).Replace('\\', '/')).Order(StringComparer.Ordinal));
            Assert.All(binaries, file => Assert.True(new FileInfo(file).Length > 32));
        }
        Dictionary<string, string> exported = Hashes(root, realCompiler);
        // only the credits file is new. compare every game and source file with the reference export.
        Assert.True(exported.Remove("Credits.txt"));
        Assert.Equal(expected.Keys.Order(StringComparer.Ordinal), exported.Keys.Order(StringComparer.Ordinal));
        Assert.All(expected, file => Assert.True(file.Value == exported[file.Key], $"{file.Key} differs from the Python app's"));
        // both folders must reach the compiler in one call.
        if (!realCompiler)
        {
            Assert.Equal(2, Assert.Single(compiler.Runs).Count);
        }
    }

    // expected paths and hashes from the reference export.
    private static Dictionary<string, string> ExpectedFiles()
    {
        string path = RepoFiles.PathOf("tests", "Plumgen.App.Tests", "TestData", "EndToEnd", "expected.json");
        using JsonDocument json = JsonDocument.Parse(File.ReadAllText(path));
        return json.RootElement.GetProperty("files").EnumerateObject().ToDictionary(file => file.Name
            .Replace("MBINs_EXMLs_Use_These/", "Ready to Install/", StringComparison.Ordinal)
            .Replace("MXMLs/", "Source Files/", StringComparison.Ordinal), file => file.Value.GetString()!);
    }

    // compare the first 16 hexadecimal digits of each sha-256 digest. normalize line endings and the case of the
    // floating-island boolean because the old exporter preserved the imported spelling.
    private static Dictionary<string, string> Hashes(string folder, bool realCompiler) =>
        Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)
            .Where(file => !realCompiler || !file.EndsWith(".MBIN", StringComparison.OrdinalIgnoreCase)).ToDictionary(
            file => Path.GetRelativePath(folder, file).Replace('\\', '/'),
            file =>
            {
                string text = File.ReadAllText(file).Replace("\r\n", "\n", StringComparison.Ordinal)
                    .Replace("<Property name=\"IsFloatingIsland\" value=\"FALSE\"/>", "<Property name=\"IsFloatingIsland\" value=\"false\"/>", StringComparison.Ordinal);
                return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)))[..16];
            });

    private static void RunUntil(Func<bool> done)
    {
        for (int i = 0; i < 100 && !done(); i++)
        {
            Dispatcher.UIThread.RunJobs();
        }
        Assert.True(done());
    }

    private static void CopyFolder(string from, string to)
    {
        foreach (string file in Directory.EnumerateFiles(from, "*", SearchOption.AllDirectories))
        {
            string target = Path.Combine(to, Path.GetRelativePath(from, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target);
        }
    }

    // simulate compilation to isolate the files produced by the editor.
    private sealed class DoNothingMbinCompiler : IMbinCompiler
    {
        public List<IReadOnlyList<string>> Runs { get; } = [];

        public string LogFile => "fake.log";

        public Task<DotNetCheck> CheckDotNetAsync(CancellationToken cancellation = default) => Task.FromResult(DotNetCheck.Fine);

        public Task<int> ConvertAsync(IReadOnlyList<string> folders, IProgress<WorkProgress>? progress = null, CancellationToken cancellation = default)
        {
            Runs.Add(folders);
            return Task.FromResult(0);
        }
    }

    // keep the test independent of github.
    private sealed class Offline : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            throw new HttpRequestException("No internet (test)");
    }
}
