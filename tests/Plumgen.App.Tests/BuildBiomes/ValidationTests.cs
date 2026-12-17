using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Plumgen.App.BuildBiomes;
using Plumgen.App.Dialogs;
using Plumgen.App.Shell;
using Plumgen.Core;
using Plumgen.Core.Biomes;
using Plumgen.Core.Common;
using Plumgen.Core.Validation;
using Plumgen.GameFiles;
using Plumgen.GameFiles.Settings;
using Plumgen.GameFiles.Tests;

namespace Plumgen.App.Tests.BuildBiomes;

/// <summary>'validate all biomes...': the window, advanced settings, and the result as one undo step.</summary>
public class ValidationTests : IDisposable
{
    private const string Grass = "MODELS/PLANETS/BIOMES/COMMON/GRASS/NEWCROSSGRASS.SCENE.MBIN";
    private const string Rock = "MODELS/PLANETS/BIOMES/BARREN/ROCKS/MEDIUMROCK.SCENE.MBIN";

    private readonly TemporaryFolder _appFolder = new();
    private readonly AppFolders _folders;
    private readonly Project _project = new();
    private readonly StatusBarViewModel _status = new();
    private readonly FakeDialogs _dialogs = new();
    private readonly string _settingsFile;

    public ValidationTests()
    {
        _folders = new AppFolders(_appFolder.Path);
        _folders.CreateMissingFolders();
        File.WriteAllText(Path.Combine(_folders.BiomeTemplates, "test.csv"),
            "Type,Filename,Placement,MinHeight,MaxHeight,MinAngle,MaxAngle,MinScale,MaxScale,MinScaleY,MaxScaleY,PatchEdgeScaling,MaxXZRotation,MaxYRotation,MaxRaise,MaxLower,DestroyedByPlayerShip,DestroyedByTerrainEdit,IsFloatingIsland,CreaturesCanEat,Coverage,FlatDensity,SlopeDensity,SlopeMultiplier,DrawDistance\n" +
            $"Instanced,{Rock},ROCKCLUMP,-1,128,0,40,0.7,0.9,1,1,0,6,180,0,0,TRUE,TRUE,FALSE,FALSE,0.2,0.05,0.05,1,Objects\n");
        _settingsFile = Path.Combine(_appFolder.Path, "user_settings.json");
        var biome = new Biome("Biomes/Lush/Meadow");
        // grass placed as grass: 'improved grass' (on by default) makes it shorter, wider, less dense
        biome.DetailObjects.Add(new Prop { ModelPath = Grass, Placement = "GRASS", MinScale = 1, MaxScale = 1.2, MinScaleY = 0.8, MaxScaleY = 1, FlatDensity = 0.6, Coverage = 0.5 });
        // an object the ship can't destroy: crashes the game (always fixed)
        biome.Objects.Add(new Prop { ModelPath = Rock, Placement = "ROCKCLUMP", MaxScale = 1, MaxYRotation = 180, DestroyedByPlayerShip = false });
        _project.Biomes.Add(biome);
    }

    public void Dispose()
    {
        _appFolder.Dispose();
        GC.SuppressFinalize(this);
    }

    private BuildBiomesViewModel NewTab() =>
        new(_project, _folders, _status, _dialogs, new SettingsStore(new UserSettings(), _settingsFile), new PythonRandom(1));

    private Biome Meadow => _project.Biomes[0];

    [AvaloniaFact]
    public async Task Going_to_step_2_runs_the_ticked_fixes_as_one_undo_step()
    {
        BuildBiomesViewModel tab = NewTab();
        _dialogs.AnswerValidate(_ => true);

        Assert.True(await tab.Validation.BeforeStep2Async());

        Prop grass = Meadow.DetailObjects[0];
        Assert.Equal(0.5, grass.MaxScaleY); // half as tall
        Assert.Equal(2.4, grass.MaxScale); // twice as wide
        Assert.Equal(0.3, grass.FlatDensity);
        Assert.Equal(1, grass.Coverage);
        Assert.True(Meadow.Objects[0].DestroyedByPlayerShip);
        Assert.StartsWith("Validated 1 biome. Changes by fix: ", _status.Message);
        Assert.Contains("Improved grass", _status.Message);
        Assert.Contains("Crash fixes (1)", _status.Message);
        Assert.False(tab.Validation.ValidateOnNext); // validated: not again by accident

        tab.UndoCommand.Execute(null);
        Assert.Equal(1, Meadow.DetailObjects[0].MaxScaleY);
        Assert.False(Meadow.Objects[0].DestroyedByPlayerShip);
        Assert.Equal("Undid: Validate all biomes.", _status.Message);
    }

    [AvaloniaFact]
    public async Task Cancel_changes_nothing_and_stays_in_step_1()
    {
        BuildBiomesViewModel tab = NewTab();

        Assert.False(await tab.Validation.BeforeStep2Async()); // no answer prepared: cancelled

        Assert.False(Meadow.Objects[0].DestroyedByPlayerShip);
        Assert.StartsWith("Validation cancelled. To continue with only the required crash fixes, clear", _status.Message, StringComparison.Ordinal);
        Assert.False(tab.UndoCommand.CanExecute(null));
    }

    [AvaloniaFact]
    public async Task The_pulsing_checkbox_works_in_the_real_window()
    {
        // its animation runs in the window: a property avalonia can't animate would throw here
        BuildBiomesViewModel tab = NewTab();
        var window = new Avalonia.Controls.Window { Content = new BuildBiomesView { DataContext = tab } };
        window.Show();

        await tab.Validation.BeforeStep2Async(); // cancelled
        for (int i = 0; i < 5; i++)
        {
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        }

        Assert.Contains("attention", window.GetVisualDescendants().OfType<Avalonia.Controls.Border>()
            .Single(border => border.Name == "ValidateOnNextFrame").Classes);
        window.Close();
    }

    [AvaloniaFact]
    public async Task After_cancelling_the_checkbox_asks_for_attention_until_its_clicked()
    {
        BuildBiomesViewModel tab = NewTab();
        Assert.False(tab.Validation.NeedsAttention);

        await tab.Validation.BeforeStep2Async(); // cancelled
        Assert.True(tab.Validation.NeedsAttention); // it pulses

        tab.Validation.ValidateOnNext = false; // the user unticks it
        Assert.False(tab.Validation.NeedsAttention);
    }

    [AvaloniaFact]
    public async Task Unticked_only_the_crash_fixes_run()
    {
        BuildBiomesViewModel tab = NewTab();
        tab.Validation.ValidateOnNext = false;

        Assert.True(await tab.Validation.BeforeStep2Async());

        Assert.Empty(_dialogs.ValidateWindowsShown);
        Assert.True(Meadow.Objects[0].DestroyedByPlayerShip);
        Assert.Equal(1, Meadow.DetailObjects[0].MaxScaleY); // 'improved grass' isn't a crash fix
    }

    [AvaloniaFact]
    public async Task Ticking_it_again_asks_first_and_the_choices_are_remembered()
    {
        BuildBiomesViewModel tab = NewTab();
        _dialogs.AnswerValidate(options =>
        {
            options.FixesColumns[0].Single(g => g.Title == "Fixes (recommended)").Options.Single(o => o.Option.Key == "improved_grass").IsChecked = false;
            return true;
        });
        await tab.Validation.BeforeStep2Async();
        Assert.Equal(1, Meadow.DetailObjects[0].MaxScaleY); // not ticked

        _dialogs.Answer(1); // decline repeated validation.
        tab.Validation.ValidateOnNext = true;
        Assert.Equal("Validate Again?", _dialogs.Asked.Single().Title);
        Assert.False(tab.Validation.ValidateOnNext);

        _dialogs.Answer(0); // yes
        tab.Validation.ValidateOnNext = true;
        Assert.True(tab.Validation.ValidateOnNext);
        await tab.Validation.BeforeStep2Async(); // cancelled in the window
        Assert.DoesNotContain("improved_grass", _dialogs.ValidateWindowsShown[1].Ticked());
        Assert.Contains("random_facing", _dialogs.ValidateWindowsShown[1].Ticked());
    }

    [AvaloniaFact]
    public async Task Advanced_settings_are_saved_and_used()
    {
        BuildBiomesViewModel tab = NewTab();
        _dialogs.EditValidationSettings(editor =>
        {
            editor.Columns[0].Single(s => s.Rows.Any(r => r.Parameter.Key == "improved_grass.width"))
                .Rows.Single(r => r.Parameter.Key == "improved_grass.width").Text = "3";
            return true;
        });
        _dialogs.AnswerValidate(options =>
        {
            options.AdvancedCommand.Execute(null);
            return true;
        });

        await tab.Validation.BeforeStep2Async();

        Assert.Equal("1 advanced setting changed", _dialogs.ValidateWindowsShown[0].AdvancedText);
        Assert.Equal(3.6, Meadow.DetailObjects[0].MaxScale); // 1.2 x 3
        Assert.Equal(3, ValidationSettingsSetting.Read(UserSettings.Load(_settingsFile))["improved_grass.width"]);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(15)]
    [InlineData(42.5)]
    [InlineData(100)]
    public void Distant_oak_chance_is_the_entered_percentage_per_eligible_tree(double percent)
    {
        var editor = new ValidationSettingsViewModel(ValidationSettings.Defaults);
        var row = editor.Columns.SelectMany(c => c).SelectMany(s => s.Rows).Single(r => r.Parameter.Key == "tree_variety.distant_oak");
        Assert.Equal("15", row.Text);
        Assert.Equal("default 15%", row.DefaultText);
        row.Text = "101";
        Assert.Null(editor.Result());
        row.Text = PythonText.FormatG(percent);
        var settings = Assert.IsType<ValidationSettings>(editor.Result());
        Assert.Equal(66, settings["tree_variety.bare_oak"]);
        var biome = new Biome("Biomes/Lush");
        var random = new PythonRandom(777);
        for (int i = 0; i < 500; i++)
        {
            biome.DistantObjects.Add(new Prop
            {
                ModelPath = "MODELS/PLANETS/BIOMES/HQLUSH/HQTREES/HQTREEREF.SCENE.MBIN",
                Placement = "FOREST",
            });
        }
        new BiomeValidator(new PythonRandom(777), settings).Validate([biome], new HashSet<string> { "tree_variety" }, null, _ => []);
        foreach (var tree in biome.DistantObjects)
        {
            Assert.Equal(random.NextDouble() < percent / 100, tree.ModelPath.Contains("LARGEOAK1", StringComparison.Ordinal));
        }
    }

    [Fact]
    public void A_number_out_of_range_is_not_saved_and_says_why()
    {
        var editor = new ValidationSettingsViewModel(ValidationSettings.Defaults);
        SettingRow row = editor.Columns.SelectMany(c => c).SelectMany(s => s.Rows).Single(r => r.Parameter.Key == "upright.max_tilt");
        row.Text = "90";

        Assert.Null(editor.Result());
        Assert.Equal("Keep tall props upright: Max tilt (MaxXZRotation) must be a number from 0 to 45.", editor.ErrorText);
        Assert.Same(row, editor.InvalidRow);

        editor.ResetToDefaultsCommand.Execute(null);
        Assert.Empty(editor.Result()!.Changed);
    }

    [Fact]
    public void The_options_window_toggles_resets_and_shows_help()
    {
        var options = new ValidateOptionsViewModel(3, ValidationOptions.DefaultKeys, 0, () => Task.FromResult(0));
        OptionGroup variety = options.FixesColumns[1].Single(g => g.Title == "Variety (random)");
        OptionGroup always = options.FixesColumns[0][0];

        Assert.False(always.HasToggle);
        Assert.False(always.Options.Single().IsEnabled);
        Assert.Equal("select all", variety.ToggleText);
        variety.ToggleCommand.Execute(null);
        Assert.All(variety.Options, o => Assert.True(o.IsChecked));
        Assert.Equal("deselect all", variety.ToggleText);

        options.ResetToDefaultsCommand.Execute(null);
        Assert.Equal(ValidationOptions.DefaultKeys.Union(ValidationOptions.RequiredKeys).Order(), options.Ticked().Order());
        options.ShowHelp(variety.Options[0]);
        Assert.StartsWith("Improve misc. planet variety: ", options.HelpText);
        var advanced = new ValidationSettingsViewModel(ValidationSettings.Defaults);
        var trees = advanced.Columns.SelectMany(column => column).Single(section => section.Rows[0].Parameter.Option == "tree_variety");
        Assert.Equal(variety.Options[0].Label, trees.Heading);
    }

    [AvaloniaFact]
    public void Vlo_requires_a_valid_multiplier_only_while_checked()
    {
        var options = new ValidateOptionsViewModel(3, ValidationOptions.DefaultKeys, 0, () => Task.FromResult(0));
        var window = new ValidateWindow { DataContext = options };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var check = window.GetVisualDescendants().OfType<CheckBox>().Single(box => box.DataContext == options.Vlo);
        var input = window.GetVisualDescendants().OfType<TextBox>().Single();
        Assert.False(check.IsChecked);
        Assert.False(input.IsEffectivelyEnabled);
        Assert.Equal("2", input.Text);

        check.IsChecked = true;
        Assert.True(input.IsEffectivelyEnabled);
        foreach (string invalid in new[] { "", "0", "12", "NaN", "trees" })
        {
            input.Text = invalid;
            Assert.False(window.ValidateButton.IsEnabled);
        }
        check.IsChecked = false;
        Assert.True(window.ValidateButton.IsEnabled);
        check.IsChecked = true;
        input.Text = "2.5";
        Assert.True(window.ValidateButton.IsEnabled);
        Assert.Equal(2.5, options.VloMultiplier.Value);
        options.ResetToDefaultsCommand.Execute(null);
        Assert.False(check.IsChecked);
        Assert.Equal("2", input.Text);
        window.Close();
    }

    [AvaloniaFact]
    public async Task Vlo_is_undoable_and_remembers_only_the_multiplier()
    {
        var tab = NewTab();
        Meadow.Landmarks.Add(new Prop
        {
            ModelPath = "MODELS/PLANETS/BIOMES/TOXIC/LARGE/FUNGALTREE.SCENE.MBIN", Placement = "FOREST",
            MinScale = 1, MaxScale = 1.5, MinScaleY = 1, MaxScaleY = 1, Coverage = 0.2, FlatDensity = 0.01,
        });
        _dialogs.AnswerValidate(options =>
        {
            Assert.False(options.Vlo.IsChecked);
            options.Vlo.IsChecked = true;
            options.VloMultiplier.Text = "2.5";
            return true;
        });
        Assert.True(await tab.Validation.BeforeStep2Async());
        Assert.Equal(3.75, Meadow.Landmarks.Single().MaxScale);
        Assert.Contains("Enlarge biome props (1)", _status.Message);

        _dialogs.Answer(0);
        tab.Validation.ValidateOnNext = true;
        _dialogs.AnswerValidate(options =>
        {
            Assert.False(options.Vlo.IsChecked);
            Assert.Equal(2.5, options.VloMultiplier.Value);
            return false;
        });
        Assert.False(await tab.Validation.BeforeStep2Async());
        Assert.Equal(3.75, Meadow.Landmarks.Single().MaxScale);
        tab.UndoCommand.Execute(null);
        Assert.Equal(1.5, Meadow.Landmarks.Single().MaxScale);
    }

    [AvaloniaFact]
    public void Both_windows_show_every_option_and_setting()
    {
        var options = new ValidateOptionsViewModel(3, ValidationOptions.DefaultKeys, 0, () => Task.FromResult(0));
        var window = new ValidateWindow { DataContext = options };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(31, ValidationOptions.All.Count);
        Assert.Equal(54, ValidationSettings.Parameters.Count);
        Assert.Empty(window.GetVisualDescendants().OfType<TabControl>());
        Assert.Equal(ValidationOptions.All.Count, window.GetVisualDescendants().OfType<CheckBox>().Count());
        Assert.InRange(window.ClientSize.Height, 1, 630);
        Assert.DoesNotContain(window.ValidateButton.GetVisualAncestors(), parent => parent is ScrollViewer);
        window.Close();

        var settings = new ValidationSettingsWindow { DataContext = new ValidationSettingsViewModel(ValidationSettings.Defaults) };
        settings.Show();
        Dispatcher.UIThread.RunJobs();
        Assert.Empty(settings.GetVisualDescendants().OfType<TabControl>());
        Assert.Equal(ValidationSettings.Parameters.Select(p => p.Key).Order(),
            settings.GetVisualDescendants().OfType<TextBox>().Select(box => Assert.IsType<SettingRow>(box.DataContext).Parameter.Key).Order());
        Assert.InRange(settings.ClientSize.Height, 1, 630);
        Assert.DoesNotContain(settings.SaveButton.GetVisualAncestors(), parent => parent is ScrollViewer);
        settings.Close();
    }
}
