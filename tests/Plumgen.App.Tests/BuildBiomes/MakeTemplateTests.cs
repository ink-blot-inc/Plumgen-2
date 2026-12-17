using Avalonia.Headless.XUnit;
using Plumgen.App.BuildBiomes;
using Plumgen.App.Shell;
using Plumgen.Core;
using Plumgen.GameFiles;
using Plumgen.GameFiles.Tests;

namespace Plumgen.App.Tests.BuildBiomes;

/// <summary>'make biome template...' (next to the biome template choice in step 1).</summary>
public class MakeTemplateTests
{
    private static readonly string TestMod = RepoFiles.PathOf("tests", "Fixtures", "_BIOMES Xmls Folder Goes Here");

    [AvaloniaFact]
    public async Task Makes_a_template_from_the_import_folder_and_lists_it()
    {
        using var appFolder = new TemporaryFolder();
        var folders = new AppFolders(appFolder.Path);
        ImportTests.CopyFolder(TestMod, Path.Combine(folders.BiomesToImport, "Trees/metadata/simulation/solarsystem"));
        File.WriteAllText(Path.Combine(folders.BiomesToImport, "Trees/skipped.MBIN"), "bad header");
        var status = new StatusBarViewModel();
        var dialogs = new FakeDialogs().AnswerText("My_Barren");
        var project = new Project();
        var tab = new BuildBiomesViewModel(project, folders, status, dialogs);

        await tab.MakeTemplate.MakeCommand.ExecuteAsync(null);

        string csv = Path.Combine(folders.BiomeTemplates, "My_Barren-unsorted.csv");
        Assert.Single(dialogs.ImportReviews);
        Assert.True(File.Exists(csv));
        Assert.Contains("My_Barren-unsorted.csv", tab.Template.Templates);
        Assert.Contains("Worlds Part 2 or later", dialogs.TextsAsked.Single().Message, StringComparison.Ordinal);
        Assert.Equal("Biome Template (CSV) Created", dialogs.Asked.Single().Title);
        Assert.Contains("70 props", status.Message, StringComparison.Ordinal);
        Assert.Empty(project.Biomes); // preserve the open project.
    }

    [AvaloniaFact]
    public async Task It_asks_which_game_version_made_the_files_and_cancelling_makes_nothing()
    {
        using var appFolder = new TemporaryFolder();
        var folders = new AppFolders(appFolder.Path);
        ImportTests.CopyFolder(TestMod, folders.BiomesToImport);
        var dialogs = new FakeDialogs().AnswerGameVersion(null); // cancel
        var status = new StatusBarViewModel();

        await new BuildBiomesViewModel(new Project(), folders, status, dialogs).MakeTemplate.MakeCommand.ExecuteAsync(null);

        Assert.Equal(1, dialogs.GameVersionsAsked);
        Assert.Empty(dialogs.TextsAsked); // no name asked
        Assert.Equal("No template made.", status.Message);
    }

    [AvaloniaFact]
    public async Task An_invalid_name_is_explained_and_asked_again()
    {
        using var appFolder = new TemporaryFolder();
        var folders = new AppFolders(appFolder.Path);
        ImportTests.CopyFolder(TestMod, folders.BiomesToImport);
        var dialogs = new FakeDialogs().AnswerText("../my template").Answer(0).AnswerText(null);
        var status = new StatusBarViewModel();
        var tab = new BuildBiomesViewModel(new Project(), folders, status, dialogs);

        await tab.MakeTemplate.MakeCommand.ExecuteAsync(null);

        Assert.Equal("Invalid Name", dialogs.Asked.Single().Title);
        Assert.Equal(2, dialogs.TextsAsked.Count);
        Assert.Equal("No template made.", status.Message);
        Assert.False(Directory.Exists(folders.BiomeTemplates) && Directory.GetFiles(folders.BiomeTemplates).Length > 0);
    }

    [AvaloniaFact]
    public async Task An_existing_template_is_only_replaced_if_the_user_says_so()
    {
        using var appFolder = new TemporaryFolder();
        var folders = new AppFolders(appFolder.Path);
        ImportTests.CopyFolder(TestMod, folders.BiomesToImport);
        Directory.CreateDirectory(folders.BiomeTemplates);
        string csv = Path.Combine(folders.BiomeTemplates, "Mine-unsorted.csv");
        File.WriteAllText(csv, "keep me");
        var dialogs = new FakeDialogs().AnswerText("Mine").Answer(1); // "no"

        await new BuildBiomesViewModel(new Project(), folders, new StatusBarViewModel(), dialogs).MakeTemplate.MakeCommand.ExecuteAsync(null);

        Assert.Equal("Replace Template?", dialogs.Asked.Single().Title);
        Assert.Equal("keep me", File.ReadAllText(csv));
    }

    [AvaloniaFact]
    public async Task With_nothing_in_the_import_folder_it_says_where_to_put_the_files()
    {
        using var appFolder = new TemporaryFolder();
        var folders = new AppFolders(appFolder.Path);
        var status = new StatusBarViewModel();
        var dialogs = new FakeDialogs();

        await new BuildBiomesViewModel(new Project(), folders, status, dialogs).MakeTemplate.MakeCommand.ExecuteAsync(null);

        Assert.True(status.IsError);
        Assert.Contains("Nothing to turn into a template", status.Message, StringComparison.Ordinal);
        Assert.Empty(dialogs.TextsAsked);
    }
}
