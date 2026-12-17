using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Plumgen.App.BuildBiomes;
using Plumgen.App.Dialogs;
using Plumgen.App.Shell;
using Plumgen.Core;
using Plumgen.Core.Biomes;
using Plumgen.GameFiles;
using Plumgen.GameFiles.Import;
using Plumgen.GameFiles.Tests;

namespace Plumgen.App.Tests.BuildBiomes;

/// <summary>'import biomes folder' in tab 1, in the real window (without a screen).</summary>
public class ImportTests
{
    [AvaloniaFact]
    public async Task Importing_shows_the_biomes_and_says_how_many()
    {
        using var appFolder = new TemporaryFolder();
        var folders = new AppFolders(appFolder.Path);
        CopyFolder(RepoFiles.PathOf("tests", "Fixtures", "_BIOMES Xmls Folder Goes Here"), folders.BiomesToImport);
        var project = new Project();
        (MainWindow window, StatusBarViewModel status) = ShowMainWindow(project, folders);
        BuildBiomesView tab = Assert.IsType<BuildBiomesView>(window.Steps.SelectedContent);

        await ((BuildBiomesViewModel)tab.DataContext!).ImportCommand.ExecuteAsync(null);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(2, project.Biomes.Count);
        Assert.Equal(17, project.Spawner.PlanetTypes.Count);
        Assert.Equal(2, tab.BiomeList.ItemCount);
        Assert.True(tab.BiomeList.IsVisible);
        Assert.Equal("Imported 2 biomes.", status.Message);
        Assert.False(status.IsError);
    }

    [AvaloniaFact]
    public async Task With_nothing_to_import_it_says_where_to_put_the_files()
    {
        using var appFolder = new TemporaryFolder();
        var folders = new AppFolders(appFolder.Path);
        (MainWindow window, StatusBarViewModel status) = ShowMainWindow(new Project(), folders);
        var tab = (BuildBiomesViewModel)((Control)window.Steps.SelectedContent!).DataContext!;

        await tab.ImportCommand.ExecuteAsync(null);

        Assert.True(status.IsError);
        Assert.Contains("Imports", status.Message);
        Assert.Empty(tab.Biomes.Rows);
    }

    private static readonly string TestMod = RepoFiles.PathOf("tests", "Fixtures", "_BIOMES Xmls Folder Goes Here");

    private static BuildBiomesViewModel NewTab(Project project, AppFolders folders, StatusBarViewModel status, FakeDialogs dialogs) =>
        new(project, folders, status, dialogs);

    [AvaloniaFact]
    public async Task With_work_loaded_it_asks_first_and_No_keeps_the_work()
    {
        using var appFolder = new TemporaryFolder();
        var folders = new AppFolders(appFolder.Path);
        CopyFolder(TestMod, folders.BiomesToImport);
        var project = new Project();
        project.Biomes.Add(new Biome("Biomes/Mine/Biome 1"));
        var status = new StatusBarViewModel();
        var dialogs = new FakeDialogs().Answer(1); // "no"

        await NewTab(project, folders, status, dialogs).ImportCommand.ExecuteAsync(null);

        Assert.Equal("Replace Current Work?", Assert.Single(dialogs.Asked).Title);
        Assert.Equal("Biomes/Mine/Biome 1", Assert.Single(project.Biomes).Name);
        Assert.Equal("Nothing imported.", status.Message);
    }

    [AvaloniaFact]
    public async Task Biomes_from_BIOMES_OBJECTS_can_be_removed_after_the_import()
    {
        using var appFolder = new TemporaryFolder();
        var folders = new AppFolders(appFolder.Path);
        CopyFolder(TestMod, folders.BiomesToImport);
        string objects = Path.Combine(folders.BiomesToImport, "BIOMES", "OBJECTS", "rocks");
        Directory.CreateDirectory(objects);
        File.Copy(Path.Combine(TestMod, "BIOMES", "barren", "barrenobjectslow.MXML"), Path.Combine(objects, "rockobjects.MXML"));
        var project = new Project();
        var status = new StatusBarViewModel();
        var dialogs = new FakeDialogs().Answer(0); // "yes" (remove them)

        BuildBiomesViewModel tab = NewTab(project, folders, status, dialogs);
        await tab.ImportCommand.ExecuteAsync(null);

        Assert.Equal("Remove Special Object Files?", Assert.Single(dialogs.Asked).Title);
        Assert.Equal(2, project.Biomes.Count);
        Assert.DoesNotContain(project.Biomes, biome => biome.Name.Contains("/Objects/", StringComparison.Ordinal));
        Assert.Equal(2, tab.Biomes.Rows.Count);
        Assert.Equal("Imported 2 biomes. Excluded 1 special object file.", status.Message);
    }

    [AvaloniaFact]
    public async Task An_outdated_planet_type_list_is_explained()
    {
        using var appFolder = new TemporaryFolder();
        var folders = new AppFolders(appFolder.Path);
        CopyFolder(RepoFiles.PathOf("tests", "Plumgen.GameFiles.Tests", "TestData", "Import", "BeforeNext", "_BIOMES Xmls Folder Goes Here"),
            folders.BiomesToImport);
        var project = new Project();
        var status = new StatusBarViewModel();
        var dialogs = new FakeDialogs().AnswerGameVersion(ImportGameVersion.BeforeNext);
        BuildBiomesViewModel tab = NewTab(project, folders, status, dialogs);

        await tab.ImportCommand.ExecuteAsync(null);

        Question warning = Assert.Single(dialogs.Asked);
        Assert.Equal("Import Finished, With a Warning", warning.Title);
        Assert.Contains($"the current game needs {ImportResult.CurrentPlanetTypeCount}", warning.Message);
        Assert.True(status.IsError);
        Assert.NotEmpty(project.Biomes);
    }

    [AvaloniaFact]
    public async Task Importing_asks_which_game_version_made_the_files_and_cancelling_imports_nothing()
    {
        using var appFolder = new TemporaryFolder();
        var folders = new AppFolders(appFolder.Path);
        CopyFolder(TestMod, folders.BiomesToImport);
        var project = new Project();
        var status = new StatusBarViewModel();
        var dialogs = new FakeDialogs().AnswerGameVersion(null); // cancel

        await NewTab(project, folders, status, dialogs).ImportCommand.ExecuteAsync(null);

        Assert.Equal(1, dialogs.GameVersionsAsked);
        Assert.Empty(project.Biomes);
        Assert.Equal("Nothing imported.", status.Message);
    }

    [AvaloniaFact]
    public async Task A_direct_numbered_BIOMES_folder_needs_no_review()
    {
        using var appFolder = new TemporaryFolder();
        var folders = new AppFolders(appFolder.Path);
        CopyFolder(Path.Combine(TestMod, "BIOMES"), Path.Combine(folders.BiomesToImport, "BIOMES2"));
        var project = new Project();
        var status = new StatusBarViewModel();
        var dialogs = new FakeDialogs().Answer(0); // "yes"

        await NewTab(project, folders, status, dialogs).ImportCommand.ExecuteAsync(null);

        Assert.Empty(dialogs.ImportReviews);
        Assert.Empty(dialogs.Asked);
        Assert.Equal(2, project.Biomes.Count);
    }

    private static (MainWindow, StatusBarViewModel) ShowMainWindow(Project project, AppFolders folders)
    {
        var status = new StatusBarViewModel();
        var window = new MainWindow { DataContext = new MainWindowViewModel(project, folders, status, new FakeDialogs()) };
        window.Show();
        return (window, status);
    }

    internal static void CopyFolder(string from, string to)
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
}
