using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Plumgen.App.BuildBiomes;
using Plumgen.App.Export;
using Plumgen.App.PlaceOnPlanets;
using Plumgen.App.Shell;
using Plumgen.Core;
using Plumgen.GameFiles;
using Plumgen.GameFiles.MbinCompiler;
using Plumgen.GameFiles.Tests;

namespace Plumgen.App.Tests.Shell;

/// <summary>the real main window, shown without a screen.</summary>
public class MainWindowTests
{
    private static MainWindow ShowMainWindow(StatusBarViewModel status)
    {
        var window = new MainWindow { DataContext = new MainWindowViewModel(new Project(), new AppFolders(Path.GetTempPath()), status, new FakeDialogs()) };
        window.Show();
        return window;
    }

    [AvaloniaFact]
    public void Shows_the_three_steps_as_tabs()
    {
        MainWindow window = ShowMainWindow(new StatusBarViewModel());

        string[] headers = window.Steps.Items.Cast<TabItem>().Select(tab => tab.Header as string ?? "").ToArray();

        Assert.Equal(["1  Build Biomes", "2  Spawner", "3  Export Mod"], headers);
        Assert.Equal(0, window.Steps.SelectedIndex);
    }

    [AvaloniaFact]
    public void Opening_a_tab_shows_its_page_and_says_so_in_the_status_bar()
    {
        MainWindow window = ShowMainWindow(new StatusBarViewModel());

        window.Steps.SelectedIndex = 1;
        Dispatcher.UIThread.RunJobs();

        Assert.IsType<PlaceOnPlanetsView>(window.Steps.SelectedContent);
        Assert.True(window.Horizon.IsEffectivelyVisible);
        Assert.Equal("Step 2 of 3: Spawner. Go back to step 1 to add a biome first.", window.StatusText.Text);

        window.Steps.SelectedIndex = 2;
        Dispatcher.UIThread.RunJobs();

        Assert.IsType<ExportView>(window.Steps.SelectedContent);
        Assert.True(window.Horizon.IsEffectivelyVisible);
    }

    [AvaloniaTheory]
    [InlineData(1200, 700)]
    [InlineData(1670, 845)]
    public void Export_progress_and_results_stay_visible_without_scrolling(int width, int height)
    {
        MainWindow window = ShowMainWindow(new StatusBarViewModel());
        window.Width = width;
        window.Height = height;
        window.Steps.SelectedIndex = 2;
        Dispatcher.UIThread.RunJobs();
        var view = Assert.IsType<ExportView>(window.Steps.SelectedContent);
        var export = Assert.IsType<ExportViewModel>(view.DataContext);
        export.ResultFolder = Path.GetTempPath();
        export.ResultText = "Previous export";
        export.IsExporting = true;
        Assert.True(export.ProgressUnknown);
        export.StepText = "Writing biomes";
        export.WorkText = "Writing Biomes/My Mod/Biome 1";
        export.ProgressUnknown = false;
        export.ProgressMaximum = 8;
        export.ProgressValue = 3;
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();

        Assert.True(view.ExportProgress.IsEffectivelyVisible);
        Assert.False(view.ResultPanel.IsVisible);
        Assert.Equal("3 / 8", export.ProgressCount);
        Assert.Equal(3, view.ExportProgress.Value);
        Assert.True(view.SettingsScroll.Extent.Height <= view.SettingsScroll.Viewport.Height + 1,
            $"Settings are {view.SettingsScroll.Extent.Height} high in a {view.SettingsScroll.Viewport.Height} viewport.");
        Assert.True(view.Checklist.TranslatePoint(default, window)!.Value.X > view.AuthorBox.TranslatePoint(default, window)!.Value.X);

        for (int i = 0; i < 50; i++)
        {
            export.Checklist.Add(new ChecklistItem(false, $"Review biome {i}", 1));
        }
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        Assert.True(view.ChecklistScroll.Extent.Height > view.ChecklistScroll.Viewport.Height);
        view.ChecklistScroll.ScrollToEnd();
        window.UpdateLayout();
        AssertInWindow(view.ExportProgress);
        AssertInWindow(view.StepText);
        AssertInWindow(view.WorkText);
        AssertInWindow(view.ExportButton);
        AssertInWindow(window.StatusText);
        Assert.DoesNotContain(view.ExportProgress.GetVisualAncestors(), parent => parent is ScrollViewer);

        export.IsExporting = false;
        export.ResultText = string.Join("\n", Enumerable.Repeat("Saved mod", 50));
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        Assert.False(view.ProgressPanel.IsVisible);
        AssertInWindow(view.OpenFolderButton);
        AssertInWindow(view.ExportButton);
        window.Close();

        void AssertInWindow(Control control)
        {
            Assert.True(control.IsEffectivelyVisible);
            Assert.True(control.Bounds.Height > 0);
            Point top = control.TranslatePoint(default, window)!.Value;
            Assert.InRange(top.Y, 0, window.ClientSize.Height - control.Bounds.Height);
        }
    }

    [AvaloniaFact]
    public void While_exporting_the_other_steps_cant_be_opened()
    {
        var status = new StatusBarViewModel();
        MainWindow window = ShowMainWindow(status);
        var main = (MainWindowViewModel)window.DataContext!;
        window.Steps.SelectedIndex = 2;
        Dispatcher.UIThread.RunJobs();

        main.Export.IsExporting = true;
        window.Steps.SelectedIndex = 0;
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(2, window.Steps.SelectedIndex);
        Assert.Equal("Please wait for the export to finish.", status.Message);
        Assert.False(main.Export.BackCommand.CanExecute(null));
    }

    [AvaloniaFact]
    public void Invalid_names_show_inline_feedback_until_corrected()
    {
        MainWindow window = ShowMainWindow(new StatusBarViewModel());
        window.Steps.SelectedIndex = 2;
        Dispatcher.UIThread.RunJobs();
        var view = Assert.IsType<ExportView>(window.Steps.SelectedContent);
        view.SpawnerNameBox.Text = "NUL";
        Assert.True(view.NameError.IsEffectivelyVisible);
        Assert.False(view.PreviewText.IsEffectivelyVisible);
        Assert.Contains("Spawner", view.NameError.Text, StringComparison.Ordinal);
        view.SpawnerNameBox.Text = "Snow";
        Assert.False(view.NameError.IsVisible);
        Assert.True(view.PreviewText.IsEffectivelyVisible);
        Assert.Contains("Snow", view.PreviewText.Text, StringComparison.Ordinal);
        window.Close();
    }

    [AvaloniaFact]
    public void Without_biomes_step_1_shows_how_to_get_started()
    {
        var project = new Project();
        var main = new MainWindowViewModel(project, new AppFolders(Path.GetTempPath()), new StatusBarViewModel(), new FakeDialogs());
        var window = new MainWindow { DataContext = main };
        window.Show();
        Border getStarted = window.GetVisualDescendants().OfType<Border>().Single(b => b.Name == "GetStarted");
        Assert.True(getStarted.IsVisible);
        Assert.False(window.Horizon.IsVisible);
        var editor = Assert.IsType<BuildBiomesView>(window.Steps.SelectedContent);
        Assert.False(editor.SearchBox.IsEffectivelyVisible);
        Assert.False(editor.ValidateOnNext.IsEffectivelyVisible);
        var start = Assert.Single(window.GetVisualDescendants().OfType<StartView>());
        Assert.Same(main.BuildBiomes.Generation.NewBiomeCommand, start.StartNewBiome.Command);
        Assert.Same(main.BuildBiomes.ImportCommand, start.StartImport.Command);
        Assert.Same(main.BuildBiomes.Presets.LoadCommand, start.StartPreset.Command);

        var biome = new Plumgen.Core.Biomes.Biome("Biomes/Mod/A");
        project.Biomes.Add(biome);
        main.BuildBiomes.Biomes.Show(biome);
        Dispatcher.UIThread.RunJobs();

        Assert.False(getStarted.IsVisible);
        Assert.True(window.Horizon.IsEffectivelyVisible);
        Assert.False(window.Horizon.IsHitTestVisible);
        Assert.True(editor.SearchBox.IsEffectivelyVisible);
        Assert.True(editor.ValidateOnNext.IsEffectivelyVisible);
        main.BuildBiomes.Biomes.DeleteCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        Assert.True(getStarted.IsEffectivelyVisible);
        Assert.False(window.Horizon.IsVisible);
        Assert.True(editor.UndoButton.IsEffectivelyVisible);
        main.BuildBiomes.UndoCommand.Execute(null);
        Assert.False(getStarted.IsVisible);
        Assert.Same(biome, main.BuildBiomes.Biomes.SelectedBiome);
        window.Close();
    }

    [AvaloniaFact]
    public void F1_and_the_status_bar_open_the_Quick_Start_Guide()
    {
        var dialogs = new FakeDialogs();
        var main = new MainWindowViewModel(new Project(), new AppFolders(Path.GetTempPath()), new StatusBarViewModel(), dialogs);

        main.QuickStartCommand.Execute(null);
        main.BuildBiomes.QuickStartCommand.Execute(null);

        Assert.Equal(2, dialogs.QuickStartsShown);
        Assert.Contains(Help.QuickStartGuide.Sections, section => section.Title == "Step 3: Export");
    }

    [AvaloniaFact]
    public void Errors_in_the_status_bar_are_marked_as_errors()
    {
        var status = new StatusBarViewModel();
        MainWindow window = ShowMainWindow(status);

        status.ShowError("PLUMGEN can't write to its folder.");
        Dispatcher.UIThread.RunJobs();

        Assert.Equal("PLUMGEN can't write to its folder.", window.StatusText.Text);
        Assert.Contains("error", window.StatusText.Classes);

        status.Show("Saved.");
        Dispatcher.UIThread.RunJobs();

        Assert.DoesNotContain("error", window.StatusText.Classes);
    }

    [AvaloniaFact]
    public async Task When_dotNET_is_missing_the_welcome_line_says_exporting_will_need_it()
    {
        using var appFolder = new TemporaryFolder();
        var folders = new AppFolders(appFolder.Path);
        Directory.CreateDirectory(folders.Tools);
        File.WriteAllText(folders.CompilerLibrary("v7.04.1"), "");
        var settings = SettingsStore.InMemory();
        settings.Settings.MbinCompilerVersion = "v7.04.1";
        var services = new ExportServices { MbinCompiler = (_, _) => throw new InvalidOperationException("Startup must not run external programs."), Updates = new MbinCompilerUpdates(new HttpClient()) };
        var status = new StatusBarViewModel();
        var main = new MainWindowViewModel(new Project(), folders, status, new FakeDialogs(), settings, services);

        await main.CheckDotNetAsync(() => new DotNetCheck(true, "8", "https://dotnet.microsoft.com/download/dotnet/8.0"));

        Assert.Equal("Welcome to PLUMGEN! Start in step 1: build your biomes. Export requires the .NET 8 Runtime. See step 3 for installation details.", status.Message);
        Assert.Contains(main.Export.Checklist, item => item.HasUrl);
    }

    // quitting

    [AvaloniaFact]
    public async Task Quitting_with_biomes_asks_first_and_No_keeps_PLUMGEN_open()
    {
        var project = new Project();
        project.Biomes.Add(new Plumgen.Core.Biomes.Biome("Biomes/Mine/Biome 1"));
        var dialogs = new FakeDialogs().Answer(1).Answer(0); // cancel, then quit
        var main = new MainWindowViewModel(project, new AppFolders(Path.GetTempPath()), new StatusBarViewModel(), dialogs);

        Assert.False(await main.ConfirmQuitAsync());
        Assert.True(await main.ConfirmQuitAsync());

        Assert.All(dialogs.Asked, question => Assert.Equal("Quit PLUMGEN?", question.Title));
        Assert.Contains("unsaved changes will be lost", dialogs.Asked[0].Message, StringComparison.Ordinal);
    }

    [AvaloniaFact]
    public async Task With_nothing_loaded_PLUMGEN_quits_without_asking()
    {
        var dialogs = new FakeDialogs();
        var main = new MainWindowViewModel(new Project(), new AppFolders(Path.GetTempPath()), new StatusBarViewModel(), dialogs);

        Assert.True(await main.ConfirmQuitAsync());
        Assert.Empty(dialogs.Asked);
    }

    [AvaloniaFact]
    public void The_step_tabs_only_show_the_step_they_cant_be_clicked()
    {
        // the steps change with next/back, which run the checks between them, e.g. 'validate all biomes'
        MainWindow window = ShowMainWindow(new StatusBarViewModel());

        Assert.All(window.Steps.Items.OfType<TabItem>(), tab =>
        {
            Assert.False(tab.IsHitTestVisible);
            Assert.False(tab.Focusable);
        });
        Assert.True(((Control)window.Steps.SelectedContent!).IsHitTestVisible); // the step's page still works
    }
}
