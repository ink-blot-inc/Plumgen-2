using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Plumgen.App.BuildBiomes;
using Plumgen.App.Dialogs;
using Plumgen.App.Shell;
using Plumgen.Core;
using Plumgen.Core.Biomes;
using Plumgen.GameFiles;
using Plumgen.GameFiles.Export;
using Plumgen.GameFiles.Import;
using Plumgen.GameFiles.Tests;

namespace Plumgen.App.Tests.BuildBiomes;

public class ImportReviewTests
{
    private static readonly string Fixture = RepoFiles.PathOf("tests", "Fixtures", "_BIOMES Xmls Folder Goes Here", "BIOMES");

    private static string Add(AppFolders folders, string name, string? fixture = null)
    {
        string path = Path.Combine(folders.BiomesToImport, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        if (fixture is null)
        {
            File.WriteAllText(path, "Never convert or parse this file");
        }
        else
        {
            File.Copy(Path.Combine(Fixture, "barren", fixture + ".MXML"), path);
        }
        return path;
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Home_screen_navigation_waits_for_import_or_cancellation(bool proceed)
    {
        using var temp = new TemporaryFolder();
        var folders = new AppFolders(temp.Path);
        Add(folders, "Mod/BIOMES/Lush/trees.MXML", "barrenobjectsfull");
        var dialogs = new FakeDialogs();
        var project = new Project();
        var shell = new MainWindowViewModel(project, folders, new StatusBarViewModel(), dialogs);
        var window = new MainWindow { DataContext = shell };
        window.Show();
        var home = Assert.IsType<BuildBiomesView>(window.Steps.SelectedContent);
        var otherSteps = window.Steps.Items.Cast<TabItem>().Skip(1).ToArray();
        Assert.True(home.NextButton.IsEffectivelyEnabled);
        dialogs.ReviewFolders = _ =>
        {
            Assert.False(home.NextButton.IsEffectivelyEnabled);
            Assert.All(otherSteps, tab => Assert.False(tab.IsEffectivelyEnabled));
            window.BuildStep.Focus();
            window.KeyPressQwerty(PhysicalKey.Tab, RawInputModifiers.Control);
            window.KeyReleaseQwerty(PhysicalKey.Tab, RawInputModifiers.Control);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(0, window.Steps.SelectedIndex);
            foreach (int step in new[] { 1, 2 })
            {
                window.Steps.SelectedIndex = step;
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(0, window.Steps.SelectedIndex);
                Assert.Empty(project.Spawner.PlanetTypes);
                Assert.Empty(dialogs.ValidateWindowsShown);
            }
            return proceed;
        };

        await shell.BuildBiomes.ImportCommand.ExecuteAsync(null);

        Assert.Single(dialogs.ImportReviews);
        Assert.Equal(proceed ? 1 : 0, project.Biomes.Count);
        Assert.True(home.NextButton.IsEffectivelyEnabled);
        Assert.All(otherSteps, tab => Assert.True(tab.IsEffectivelyEnabled));
    }

    [AvaloniaFact]
    public async Task A_failed_first_mbin_leaves_the_filename_and_error_visible()
    {
        using var temp = new TemporaryFolder();
        var folders = new AppFolders(temp.Path);
        Add(folders, "BIOMES/BIOMEFILENAMES.MBIN");
        var status = new StatusBarViewModel();
        var tab = new BuildBiomesViewModel(new Project(), folders, status, new FakeDialogs());
        await tab.ImportCommand.ExecuteAsync(null);
        Dispatcher.UIThread.RunJobs();
        Assert.True(status.IsError, status.Message);
        Assert.Contains("BIOMEFILENAMES.MBIN", status.Message);
        Assert.Contains("header", status.Message);
        Assert.True(tab.ImportCommand.CanExecute(null));
        Assert.True(tab.NextCommand.CanExecute(null));
    }

    [AvaloniaFact]
    public void Late_file_updates_cannot_overwrite_the_final_status()
    {
        var status = new StatusBarViewModel();
        using (var updates = new ImportStatus<int>(status, i => $"File {i}"))
        {
            for (int i = 1; i <= 8851; i++)
            {
                updates.Report(i);
            }
            Dispatcher.UIThread.RunJobs();
            Assert.Equal("File 8851", status.Message);
            updates.Report(8852);
        }
        status.ShowError("Stopped");
        Dispatcher.UIThread.RunJobs();
        Assert.True(status.IsError);
        Assert.Equal("Stopped", status.Message);
    }

    [Fact]
    public void A_large_custom_mod_can_be_filtered_and_selected_in_batches()
    {
        using var temp = new TemporaryFolder();
        var folders = new AppFolders(temp.Path);
        for (int i = 0; i < 200; i++)
        {
            Add(folders, $"Trees/Variants/{i}/forest.EXML");
        }
        Add(folders, "Trees/Other/skip.MBIN");
        var plan = ImportPlan.Scan(folders.BiomesToImport, TestContext.Current.CancellationToken);
        var review = new ImportReviewViewModel(plan);
        Assert.False(review.CanContinue);
        Assert.Equal(2, review.Rows.Count);
        review.Search = "Variants";
        review.SelectShownCommand.Execute(null);
        Assert.Equal(200, review.Count);
        review.Search = "missing";
        Assert.True(review.NoMatches);
        review.ClearShownCommand.Execute(null);
        review.Search = null;
        Assert.True(review.Rows.Single(row => row.Path == "Variants").Checked);
        Assert.False(review.Rows.Single(row => row.Path == "Other").Checked);
        Assert.Equal(200, plan.SelectedCount);
    }

    [AvaloniaFact]
    public async Task Biomes_without_a_planet_list_import_without_a_crash_warning()
    {
        using var temp = new TemporaryFolder();
        var folders = new AppFolders(temp.Path);
        Add(folders, "Trees/BIOMES/forest.MXML", "barrenobjectsfull");
        var dialogs = new FakeDialogs();
        var status = new StatusBarViewModel();
        var project = new Project();

        await new BuildBiomesViewModel(project, folders, status, dialogs).ImportCommand.ExecuteAsync(null);

        Assert.Single(project.Biomes);
        Assert.Empty(project.Spawner.PlanetTypes);
        Assert.Empty(dialogs.Asked);
        Assert.False(status.IsError);
        Assert.Equal("Imported 1 biome.", status.Message);
    }

    [AvaloniaFact]
    public async Task Selecting_a_folder_without_biomes_leaves_existing_work_untouched()
    {
        using var temp = new TemporaryFolder();
        var folders = new AppFolders(temp.Path);
        Add(folders, "Other/colour.MXML");
        var dialogs = new FakeDialogs { ReviewFolders = review => { review.SelectShownCommand.Execute(null); return true; } };
        dialogs.Answer(0);
        var project = new Project();
        project.Biomes.Add(new Biome("Mine"));
        var status = new StatusBarViewModel();
        await new BuildBiomesViewModel(project, folders, status, dialogs).ImportCommand.ExecuteAsync(null);
        Assert.Equal("Mine", Assert.Single(project.Biomes).Name);
        Assert.True(status.IsError);
        Assert.Contains("No biomes", status.Message);
    }

    [AvaloniaFact]
    public async Task Nested_definitions_are_preselected_but_models_and_unrelated_files_are_left_alone()
    {
        using var temp = new TemporaryFolder();
        var folders = new AppFolders(temp.Path);
        ImportTests.CopyFolder(Fixture, Path.Combine(folders.BiomesToImport, "MyMod/METADATA/SIMULATION/SOLARSYSTEM/biomes"));
        Add(folders, "MyMod/MODELS/PLANETS/BIOMES/Lush/grass.MBIN");
        Add(folders, "MODELS/PLANETS/BIOMES/trees.MBIN");
        Add(folders, "MyMod/METADATA/other.MBIN");
        var project = new Project();
        var dialogs = new FakeDialogs();
        var status = new StatusBarViewModel();

        await new BuildBiomesViewModel(project, folders, status, dialogs).ImportCommand.ExecuteAsync(null);

        var review = Assert.Single(dialogs.ImportReviews);
        Assert.Equal(4, review.Count);
        Assert.Equal(2, review.Mods.Count);
        Assert.Equal(2, project.Biomes.Count);
        Assert.All(project.Biomes, biome => Assert.StartsWith("Biomes/Barren/", biome.Name));
        Assert.Equal(17, project.Spawner.PlanetTypes.Count);
        Assert.False(status.IsError);
    }

    [AvaloniaFact]
    public async Task Custom_mod_allows_multiple_folders_in_one_review_with_other_mods()
    {
        using var temp = new TemporaryFolder();
        var folders = new AppFolders(temp.Path);
        Add(folders, "BIOMES/Lush/regular.MXML", "barrenobjectsfull");
        Add(folders, "Custom/pack/one/a.MXML", "barrenobjectsfull");
        Add(folders, "Custom/pack/two/b.MXML", "barrenobjectslow");
        Add(folders, "Custom/other/skip.mbin");
        Add(folders, "OtherMod/skip.mbin");
        Add(folders, "loose.MBIN");
        var project = new Project();
        var dialogs = new FakeDialogs
        {
            ReviewFolders = review =>
            {
                Assert.Equal(4, review.Mods.Count);
                Assert.Contains("No BIOMES folder found in Custom", review.Current.Hint);
                Assert.Equal(1, review.Count);
                review.Search = "PACK";
                Assert.Equal(2, review.Rows.Count);
                review.SelectShownCommand.Execute(null);
                review.Search = "one";
                review.ClearShownCommand.Execute(null);
                Assert.Equal(2, review.Count);
                review.Search = "";
                var pack = review.Rows.Single(r => r.Path == "pack");
                Assert.Null(pack.Checked);
                pack.Checked = true;
                Assert.Equal(3, review.Count);
                return true;
            }
        };

        await new BuildBiomesViewModel(project, folders, new StatusBarViewModel(), dialogs).ImportCommand.ExecuteAsync(null);

        Assert.Single(dialogs.ImportReviews);
        Assert.Equal(3, project.Biomes.Count);
        Assert.Contains(project.Biomes, b => b.Name == "Biomes/Pack/Two/B");
        Assert.Contains(project.Biomes, b => b.Name == "Biomes/Lush/Regular");
    }

    [AvaloniaFact]
    public async Task Cancelling_review_keeps_the_project_without_asking_to_replace_or_convert()
    {
        using var temp = new TemporaryFolder();
        var folders = new AppFolders(temp.Path);
        Add(folders, "Mod/BIOMES/old.MBIN");
        var project = new Project();
        project.Biomes.Add(new Biome("Mine"));
        var dialogs = new FakeDialogs { ReviewFolders = _ => false };
        var tab = new BuildBiomesViewModel(project, folders, new StatusBarViewModel(), dialogs);

        await tab.ImportCommand.ExecuteAsync(null);

        Assert.Single(dialogs.ImportReviews);
        Assert.Empty(dialogs.Asked);
        Assert.Equal(0, dialogs.GameVersionsAsked);
        Assert.Equal("Mine", Assert.Single(project.Biomes).Name);
        Assert.False(tab.IsImporting);
    }

    [AvaloniaFact]
    public async Task Manual_review_of_direct_folders_supports_resets_and_individual_subfolders()
    {
        using var temp = new TemporaryFolder();
        var folders = new AppFolders(temp.Path);
        Add(folders, "BIOMES/a.MBIN");
        Add(folders, "BIOMES/Lush/trees.MXML", "barrenobjectsfull");
        Add(folders, "2BIOMES/rocks.MBIN");
        var project = new Project();
        var dialogs = new FakeDialogs
        {
            ReviewFolders = review =>
            {
                var window = new ImportReviewWindow { DataContext = review };
                window.Show();
                Dispatcher.UIThread.RunJobs();
                review.ClearAllCommand.Execute(null);
                Assert.False(review.CanContinue);
                review.RestoreDefaultsCommand.Execute(null);
                Assert.Equal(3, review.Count);
                review.ClearShownCommand.Execute(null);
                review.Current = review.Mods.Single(m => m.Mod.Name == "BIOMES");
                Assert.Single(review.Rows).ExpandCommand.Execute(null);
                Assert.Equal(3, review.Rows.Count);
                Assert.Equal("Lush", review.Rows[2].Label);
                Assert.Equal("BIOMES/Lush", review.Rows[2].Path);
                review.Search = "lush";
                Assert.Equal("BIOMES/Lush", Assert.Single(review.Rows).Label);
                review.Search = "";
                review.Rows[1].Checked = false;
                Assert.Null(review.Rows[0].Checked);
                Assert.Equal(1, review.Count);
                Dispatcher.UIThread.RunJobs();
                window.Close();
                return true;
            }
        };

        await new BuildBiomesViewModel(project, folders, new StatusBarViewModel(), dialogs).ChooseFoldersCommand.ExecuteAsync(null);

        Assert.Equal("Biomes/Lush/Trees", Assert.Single(project.Biomes).Name);
    }

    [AvaloniaFact]
    public async Task Custom_sub_biome_survives_temporary_folder_cleanup_and_undo_copy()
    {
        using var temp = new TemporaryFolder();
        var folders = new AppFolders(temp.Path);
        string file = Add(folders, "Mod/BIOMES/woods/custombiome.MXML", "barrenbiome");
        var project = new Project();
        var dialogs = new FakeDialogs();
        await new BuildBiomesViewModel(project, folders, new StatusBarViewModel(), dialogs).ImportCommand.ExecuteAsync(null);
        var sub = Assert.Single(project.Spawner.Copy().SubBiomes);
        Assert.Equal(File.ReadAllText(file), sub.ImportedXml);
        File.Delete(file);
        string output = temp.File("Output");
        new SpawnerExport(temp.Path).WriteSubBiome(sub, output, sub.Filename);
        Assert.True(File.Exists(Path.Combine(output, "metadata/simulation/solarsystem/BIOMES/woods/custombiome.MXML")));
    }
}
