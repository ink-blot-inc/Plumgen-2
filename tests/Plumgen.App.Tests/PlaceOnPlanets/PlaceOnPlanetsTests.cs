using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Plumgen.App.BuildBiomes;
using Plumgen.App.PlaceOnPlanets;
using Plumgen.App.Shell;
using Plumgen.Core;
using Plumgen.Core.Biomes;
using Plumgen.Core.Planets;
using Plumgen.GameFiles;
using Plumgen.GameFiles.GameData;
using Plumgen.GameFiles.Tests;

namespace Plumgen.App.Tests.PlaceOnPlanets;

/// <summary>step 2, 'spawner', and getting there from step 1.</summary>
public class PlaceOnPlanetsTests : IDisposable
{
    private const string FrozenTree = "MODELS/PLANETS/BIOMES/FROZEN/LARGEPROPS/LARGETREE.SCENE.MBIN";

    private readonly TemporaryFolder _appFolder = new();
    private readonly Project _project = new();
    private readonly StatusBarViewModel _status = new();
    private readonly FakeDialogs _dialogs = new();

    public PlaceOnPlanetsTests()
    {
        var frozen = new Biome("Biomes/My Mod/Snowfield");
        frozen.Landmarks.Add(new Prop { ModelPath = FrozenTree, Placement = "FOREST" });
        _project.Biomes.Add(frozen);
        _project.Biomes.Add(new Biome("Biomes/My Mod/Empty"));
    }

    public void Dispose()
    {
        _appFolder.Dispose();
        GC.SuppressFinalize(this);
    }

    // step 2 on the vanilla planet settings
    private PlaceOnPlanetsViewModel Step2()
    {
        _project.Spawner = VanillaSpawner.Load();
        var step = new PlaceOnPlanetsViewModel(_project, _status, _dialogs);
        step.Show();
        return step;
    }

    private static void PickBaseOf(PlaceOnPlanetsViewModel step, string shortName)
    {
        step.SelectedSubBiome = step.SubBiomes.First(s => s.ShortName == shortName);
        step.SelectedTileType = step.TileTypes[0];
    }

    private const string SnowfieldFile = "METADATA/SIMULATION/SOLARSYSTEM/BIOMES/MY_MOD/SNOWFIELD.MBIN";

    [AvaloniaFact]
    public void Placement_feedback_matches_export_for_universal_and_imported_paths_with_duplicate_short_names()
    {
        _project.Biomes.Add(new Biome("Biomes/Other/Snowfield"));
        PlaceOnPlanetsViewModel step = Step2();
        _project.Spawner.UniversalTileTypes[0].ObjectFiles.Add(@"metadata\simulation\solarsystem\biomes\my mod\snowfield.mbin");
        step.Show();
        step.SelectAllCommand.Execute(null);
        step.SelectUnplacedCommand.Execute(null);

        Assert.Equal("1 of 3 placed", step.PlacementSummary);
        Assert.Equal([false, true, true], step.Biomes.Select(row => row.IsSelected));
        Assert.Equal(["Empty", "Snowfield"], GameFiles.Export.ExportChecks.UnplacedBiomes(_project));
        step.AddToUniversalCommand.Execute(null);
        Assert.False(step.HasUnplaced);
        Assert.Empty(GameFiles.Export.ExportChecks.UnplacedBiomes(_project));
        step.UndoCommand.Execute(null);
        Assert.Equal(2, step.UnplacedCount);
        step.RedoCommand.Execute(null);
        Assert.Equal("3 of 3 placed", step.PlacementSummary);
    }

    [AvaloniaFact]
    public async Task Fill_requires_selection_and_confirmation_and_only_changes_empty_planet_rows_in_one_undo_step()
    {
        PlaceOnPlanetsViewModel step = Step2();
        PickBaseOf(step, "Lush");
        step.Biomes[0].IsSelected = true;
        step.AddToTileTypeCommand.Execute(null);
        int before = step.EmptyRowCount;
        Assert.True(before > 0);
        string[] universal = step.UniversalFiles.ToArray();
        step.DeselectAllCommand.Execute(null);
        await step.FillEmptyRowsCommand.ExecuteAsync(null);
        Assert.Empty(_dialogs.Asked);
        step.SelectUnplacedCommand.Execute(null);
        _dialogs.Answer(1).Answer(0);
        await step.FillEmptyRowsCommand.ExecuteAsync(null);
        Assert.Equal(before, step.EmptyRowCount);
        await step.FillEmptyRowsCommand.ExecuteAsync(null);
        Assert.False(step.HasEmptyRows);
        Assert.False(step.HasUnplaced);
        Assert.Equal([SnowfieldFile], step.TileTypeFiles);
        Assert.Equal(universal, step.UniversalFiles);
        Assert.Empty(GameFiles.Export.ExportChecks.Warnings(_project));
        step.UndoCommand.Execute(null);
        Assert.Equal(before, step.EmptyRowCount);
        Assert.Equal(1, step.UnplacedCount);
        step.RedoCommand.Execute(null);
        Assert.False(step.HasEmptyRows);
    }

    [AvaloniaFact]
    public void Auto_place_keeps_a_manual_universal_placement_without_a_false_warning()
    {
        PlaceOnPlanetsViewModel step = Step2();
        step.Biomes[1].IsSelected = true;
        step.AddToUniversalCommand.Execute(null);
        step.AutoPlaceCommand.Execute(null);
        Assert.False(step.HasUnplaced);
        Assert.False(_status.IsError);
    }

    [AvaloniaFact]
    public void Auto_Place_puts_biomes_on_matching_planet_types_and_undo_takes_them_off()
    {
        PlaceOnPlanetsViewModel step = Step2();

        step.AutoPlaceCommand.Execute(null);

        var frozenTypes = _project.Spawner.SubBiomes.Where(s => s.TileTypes[0].ObjectFiles.Contains(SnowfieldFile)).ToList();
        Assert.NotEmpty(frozenTypes);
        Assert.All(frozenTypes, s => Assert.Contains("frozen", s.Filename, StringComparison.OrdinalIgnoreCase));
        Assert.StartsWith("Auto-placed 1 of 2 biomes", _status.Message);
        Assert.Contains("No matching planet type for: Empty", _status.Message);
        Assert.True(_status.IsError);

        step.UndoCommand.Execute(null);
        Assert.DoesNotContain(_project.Spawner.SubBiomes, s => s.TileTypes[0].ObjectFiles.Contains(SnowfieldFile));
        Assert.Equal("Undid: Auto-place biomes by props.", _status.Message);
    }

    [AvaloniaFact]
    public void Selected_biomes_are_added_to_the_selected_tile_type_once_and_can_be_removed()
    {
        PlaceOnPlanetsViewModel step = Step2();
        step.AddToTileTypeCommand.Execute(null);
        Assert.Equal("First click a tile type row (e.g. 'Base 1') under 'Sub-Biome Tile Types'.", _status.Message);

        PickBaseOf(step, "Lush");
        step.AddToTileTypeCommand.Execute(null);
        Assert.Equal("Select one or more biomes in 'Your Biomes' (left) first.", _status.Message);

        step.Biomes[0].IsSelected = true;
        step.AddToTileTypeCommand.Execute(null);
        Assert.Equal(SnowfieldFile, step.TileTypeFiles[^1]);
        Assert.Equal("Added 1 biome to Lush > Base 1.", _status.Message);
        step.AddToTileTypeCommand.Execute(null);
        Assert.Equal("Added 0 biomes to Lush > Base 1. (1 already there.)", _status.Message);
        Assert.Equal("↶ Undo: Add biomes to Lush > Base 1", step.UndoLabel); // an empty addition must not create an undo step.

        step.TileFileSelection.Select(step.TileTypeFiles.Count - 1);
        step.RemoveFromTileTypeCommand.Execute(null);
        Assert.DoesNotContain(SnowfieldFile, step.TileTypeFiles);

        step.UndoCommand.Execute(null);
        Assert.Equal("Lush", step.SelectedSubBiome?.ShortName); // what was selected comes back
        Assert.Contains(SnowfieldFile, step.TileTypeFiles);
    }

    [AvaloniaFact]
    public void Allow_duplicates_applies_to_both_Add_buttons_and_removes_the_selected_occurrence()
    {
        var step = Step2();
        PickBaseOf(step, "Lush");
        var view = new PlaceOnPlanetsView { DataContext = step };
        var window = new Window { Content = view, Width = 1200, Height = 600 };
        window.Show();
        try
        {
            step.SelectAllCommand.Execute(null);
            Assert.False(view.AllowDuplicatesBox.IsChecked);
            step.AddToTileTypeCommand.Execute(null);
            string[] once = [.. step.TileTypeFiles];
            Assert.Equal(2, once.Length);

            view.AllowDuplicatesBox.IsChecked = true;
            Assert.True(step.AllowDuplicates);
            step.AddToTileTypeCommand.Execute(null);
            Assert.Equal(once.Concat(once), step.TileTypeFiles);
            step.UndoCommand.Execute(null);
            Assert.Equal(once, step.TileTypeFiles);
            step.RedoCommand.Execute(null);
            Assert.Equal(once.Concat(once), step.TileTypeFiles);

            step.AddToUniversalCommand.Execute(null);
            string[] universalOnce = [.. step.UniversalFiles];
            step.AddToUniversalCommand.Execute(null);
            Assert.Equal(universalOnce.Concat(once), step.UniversalFiles);
            view.UniversalFileList.SelectedIndex = universalOnce.Length;
            step.RemoveFromUniversalCommand.Execute(null);
            Assert.Equal(universalOnce.Append(once[1]), step.UniversalFiles);
            step.UndoCommand.Execute(null);
            Assert.Equal(universalOnce.Concat(once), step.UniversalFiles);

            view.AllowDuplicatesBox.IsChecked = false;
            step.AddToUniversalCommand.Execute(null);
            Assert.Equal(universalOnce.Concat(once), step.UniversalFiles);
            PickBaseOf(step, "Lush");
            step.AddToTileTypeCommand.Execute(null);
            Assert.Equal(once.Concat(once), step.TileTypeFiles);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void Auto_place_repeats_only_matches_and_toggling_off_preserves_copies()
    {
        var step = Step2();
        PickBaseOf(step, "Frozen");
        step.AutoPlaceCommand.Execute(null);
        step.AutoPlaceCommand.Execute(null);
        Assert.Equal([SnowfieldFile], step.TileTypeFiles);
        step.AllowDuplicates = true;
        step.AutoPlaceCommand.Execute(null);
        Assert.Equal([SnowfieldFile, SnowfieldFile], step.TileTypeFiles);
        Assert.Equal(1, step.UnplacedCount);
        Assert.DoesNotContain(_project.Spawner.SubBiomes, sub =>
            !sub.Filename.Contains("frozen", StringComparison.OrdinalIgnoreCase) && sub.TileTypes[0].ObjectFiles.Contains(SnowfieldFile));

        step.AllowDuplicates = false;
        step.AutoPlaceCommand.Execute(null);
        Assert.Equal([SnowfieldFile, SnowfieldFile], step.TileTypeFiles);
        step.UndoCommand.Execute(null);
        Assert.Equal([SnowfieldFile], step.TileTypeFiles);
        step.RedoCommand.Execute(null);
        Assert.Equal([SnowfieldFile, SnowfieldFile], step.TileTypeFiles);
    }

    [AvaloniaTheory]
    [InlineData(true, 2)]
    [InlineData(false, 1)]
    public async Task Fill_empty_rows_respects_duplicate_setting_without_touching_populated_rows(bool allow, int copies)
    {
        _project.Biomes.Add(new Biome("BIOMES/My_Mod/Snowfield"));
        var step = Step2();
        PickBaseOf(step, "Lush");
        step.Biomes[0].IsSelected = true;
        step.AddToTileTypeCommand.Execute(null);
        step.Biomes[2].IsSelected = true;
        step.AllowDuplicates = allow;
        _dialogs.Answer(0);
        await step.FillEmptyRowsCommand.ExecuteAsync(null);
        Assert.Equal([SnowfieldFile], step.TileTypeFiles);
        PickBaseOf(step, "Frozen");
        Assert.Equal(Enumerable.Repeat(SnowfieldFile, copies), step.TileTypeFiles);
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void Remove_selected_placements_by_button_or_delete_and_undo_together(bool button)
    {
        var step = Step2();
        var view = new PlaceOnPlanetsView { DataContext = step };
        var window = new Window { Content = view, Width = 1400, Height = 850 };
        window.Show();
        var sub = step.SubBiomes.First(s => s.ShortName == "Lush");
        string[] files = ["A.MBIN", "B.MBIN", "A.MBIN", "C.MBIN"];
        sub.SubBiome.TileTypes[0].ObjectFiles.AddRange(files);
        PickBaseOf(step, "Lush");
        window.UpdateLayout();

        void Click(Control target, RawInputModifiers modifiers = RawInputModifiers.None)
        {
            var point = target.TranslatePoint(new Point(target.Bounds.Width / 2, target.Bounds.Height / 2), window)!.Value;
            window.MouseMove(point);
            window.MouseDown(point, MouseButton.Left, modifiers);
            window.MouseUp(point, MouseButton.Left, modifiers);
            Dispatcher.UIThread.RunJobs();
        }

        var list = view.TileTypeFileList;
        Click(list.ContainerFromIndex(2)!);
        Click(list.ContainerFromIndex(3)!);
        Assert.Equal(2, step.TileFileSelection.Count);
        if (button)
        {
            Click(view.RemoveFromTileTypeButton);
        }
        else
        {
            window.KeyPressQwerty(PhysicalKey.Delete, RawInputModifiers.None);
            window.KeyReleaseQwerty(PhysicalKey.Delete, RawInputModifiers.None);
        }
        Assert.Equal(["A.MBIN", "B.MBIN"], step.TileTypeFiles);
        Assert.Equal(0, step.TileFileSelection.Count);
        step.UndoCommand.Execute(null);
        Assert.Equal(files, step.TileTypeFiles);
        Assert.False(step.CanUndo);
        window.UpdateLayout();
        Click(list.ContainerFromIndex(0)!);
        Assert.Equal(1, step.TileFileSelection.Count);
        Click(list.ContainerFromIndex(2)!, RawInputModifiers.Shift);
        Assert.Equal(3, step.TileFileSelection.Count);
        view.BiomeList.ContainerFromIndex(0)!.Focus();
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(0, step.TileFileSelection.Count);
        Click(list.ContainerFromIndex(1)!);
        step.SelectedTileType = step.TileTypes[1];
        Assert.Equal(0, step.TileFileSelection.Count);
        window.Close();
    }

    [AvaloniaFact]
    public async Task New_universal_tile_types_must_be_typed_right()
    {
        PlaceOnPlanetsViewModel step = Step2();

        _dialogs.AnswerText("Cave 0.5");
        await step.NewTileTypeCommand.ExecuteAsync(null);
        Assert.Equal("Invalid Tile Type", _dialogs.Asked[^1].Title);

        _dialogs.AnswerText("Cave2 0.5");
        await step.NewTileTypeCommand.ExecuteAsync(null);
        Assert.Equal("Tile Type Exists", _dialogs.Asked[^1].Title);

        _dialogs.AnswerText("Cave3 0.5");
        await step.NewTileTypeCommand.ExecuteAsync(null);
        Assert.Equal("Cave3 0.5", step.SelectedUniversal?.Label);
        Assert.Equal(6, _project.Spawner.UniversalTileTypes.Count);

        step.Biomes[1].IsSelected = true;
        step.AddToUniversalCommand.Execute(null);
        Assert.Equal(["METADATA/SIMULATION/SOLARSYSTEM/BIOMES/MY_MOD/EMPTY.MBIN"], step.UniversalFiles);

        step.DeleteTileTypeCommand.Execute(null);
        Assert.Equal(5, _project.Spawner.UniversalTileTypes.Count);
    }

    [AvaloniaFact]
    public async Task Start_planets_must_be_planet_types()
    {
        PlaceOnPlanetsViewModel step = Step2();

        _dialogs.AnswerText("Lush");
        await step.AddStartPlanetCommand.ExecuteAsync(null);
        Assert.Equal("Lush", _project.Spawner.ValidStartPlanets[^1]);

        _dialogs.AnswerText("Lsuh").Answer(1); // reject the misspelled entry.
        await step.AddStartPlanetCommand.ExecuteAsync(null);
        Assert.Equal("Unknown Planet Type", _dialogs.Asked[^1].Title);
        Assert.DoesNotContain("Lsuh", _project.Spawner.ValidStartPlanets);

        step.SelectedStartPlanet = "Lush";
        step.RemoveStartPlanetCommand.Execute(null);
        Assert.Equal(["Toxic", "Scorched", "Radioactive", "Frozen"], _project.Spawner.ValidStartPlanets);
    }

    [AvaloniaFact]
    public void Weights_are_saved_when_they_are_numbers()
    {
        PlaceOnPlanetsViewModel step = Step2();
        step.SelectedWeightPlanet = "Toxic";
        step.SelectedWeight = step.Weights[1];

        step.WeightText = "0.25";
        step.SaveWeightCommand.Execute(null);
        step.PurpleWeightText = "x";
        step.SavePurpleWeightCommand.Execute(null);

        SubBiomeFileOption saved = _project.Spawner.PlanetTypes.Single(p => p.Name == "Toxic").SubBiomeFiles[1];
        Assert.Equal(0.25, saved.Weight);
        Assert.Equal("A weight must be a number of 0 or more, e.g. 0.16 or 1.", _status.Message);
        Assert.Same(step.Weights[1], step.SelectedWeight); // still selected after saving
    }

    [AvaloniaFact]
    public void Reset_to_vanilla_is_one_undo_step()
    {
        PlaceOnPlanetsViewModel step = Step2();
        step.AddAllCommand.Execute(null);

        step.ResetToVanillaCommand.Execute(null);
        Assert.DoesNotContain(_project.Spawner.SubBiomes, s => s.TileTypes[0].ObjectFiles.Contains(SnowfieldFile));

        step.UndoCommand.Execute(null);
        Assert.All(_project.Spawner.SubBiomes, s => Assert.Contains(SnowfieldFile, s.TileTypes[0].ObjectFiles));
    }

    // getting to step 2

    private (MainWindow Window, MainWindowViewModel Shell) ShowMainWindow()
    {
        var shell = new MainWindowViewModel(_project, new AppFolders(_appFolder.Path), _status, _dialogs);
        var window = new MainWindow { DataContext = shell };
        window.Show();
        return (window, shell);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Next_stays_on_build_until_validation_finishes(bool accept)
    {
        (MainWindow window, MainWindowViewModel shell) = ShowMainWindow();
        var visited = new List<int>();
        window.Steps.SelectionChanged += (_, e) =>
        {
            if (e.Source == window.Steps)
            {
                visited.Add(window.Steps.SelectedIndex);
            }
        };
        _dialogs.AnswerValidate(_ =>
        {
            Assert.Empty(visited);
            Assert.Equal(0, shell.SelectedStepIndex);
            Assert.IsType<BuildBiomesView>(window.Steps.SelectedContent);
            return accept;
        });

        await shell.BuildBiomes.NextCommand.ExecuteAsync(null);
        Dispatcher.UIThread.RunJobs();

        Assert.Single(_dialogs.ValidateWindowsShown);
        Assert.Equal(accept ? [1] : Array.Empty<int>(), visited);
        Assert.Equal(accept ? 1 : 0, window.Steps.SelectedIndex);
    }

    [AvaloniaFact]
    public void Add_all_handles_twenty_thousand_biomes_and_undo_with_a_tile_selected()
    {
        for (int i = 0; i < 20_000; i++)
        {
            _project.Biomes.Add(new Biome($"Biomes/Mod/Region {i % 20}/Biome {i}"));
        }
        var step = Step2();
        var view = new PlaceOnPlanetsView { DataContext = step };
        var window = new Avalonia.Controls.Window { Content = view, Width = 1400, Height = 800 };
        window.Show();
        PickBaseOf(step, "Lush");
        step.Biomes[1].IsSelected = true;
        var before = step.TileTypeFiles.ToArray();
        window.UpdateLayout();

        step.AddAllCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();

        Assert.Equal(0, step.UnplacedCount);
        Assert.True(step.Biomes[1].IsSelected);
        Assert.Equal(before.Length + _project.Biomes.Count, step.TileTypeFiles.Count);
        Assert.Equal(step.TileTypeFiles.Count, view.TileTypeFileList.ItemCount);
        string last = SpawnerReferences.PathOf(_project.Biomes[^1].Name);
        Assert.All(_project.Spawner.SubBiomes, sub => Assert.Equal(last, sub.TileTypes[0].ObjectFiles[^1]));
        step.AddAllCommand.Execute(null); // repeating the action must not add duplicates or another undo step.
        step.UndoCommand.Execute(null);
        Assert.Equal(before, step.TileTypeFiles);
        Assert.Equal(_project.Biomes.Count, step.UnplacedCount);
        step.RedoCommand.Execute(null);
        Assert.Equal(last, step.TileTypeFiles[^1]);

        step.AllowDuplicates = true;
        step.AddAllCommand.Execute(null);
        Assert.Equal(before.Length + 2 * _project.Biomes.Count, step.TileTypeFiles.Count);
        Assert.All(_project.Spawner.SubBiomes, sub =>
            Assert.Equal(2, sub.TileTypes[0].ObjectFiles.Count(file => file == last)));
        step.AllowDuplicates = false;
        step.AddAllCommand.Execute(null);
        Assert.Equal("No new placements.", _status.Message);
        step.UndoCommand.Execute(null);
        Assert.Equal(before.Length + _project.Biomes.Count, step.TileTypeFiles.Count);
        window.Close();
    }

    [AvaloniaFact]
    public void Next_with_no_planet_settings_fills_in_the_vanilla_ones_and_runs_the_crash_fixes()
    {
        (MainWindow window, MainWindowViewModel shell) = ShowMainWindow();
        shell.BuildBiomes.Validation.ValidateOnNext = false;
        _project.Biomes[0].Objects.Add(new Prop { ModelPath = FrozenTree, Placement = "FOREST", DestroyedByPlayerShip = false });

        shell.BuildBiomes.NextCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(1, shell.SelectedStepIndex);
        Assert.IsType<PlaceOnPlanetsView>(window.Steps.SelectedContent);
        Assert.Equal(103, shell.PlaceOnPlanets.SubBiomes.Count);
        Assert.Empty(_dialogs.Asked); // populate missing settings automatically for an empty project.
        Assert.True(_project.Biomes[0].Objects[0].DestroyedByPlayerShip);
        Assert.Equal(2, shell.PlaceOnPlanets.Biomes.Count);
    }

    [AvaloniaFact]
    public void Cancelling_the_Validate_window_stays_in_step_1()
    {
        (MainWindow window, MainWindowViewModel shell) = ShowMainWindow();

        window.Steps.SelectedIndex = 1; // clicking the tab is the same as 'next'
        Dispatcher.UIThread.RunJobs();

        Assert.Single(_dialogs.ValidateWindowsShown);
        Assert.Equal(0, shell.SelectedStepIndex);
        Assert.IsType<BuildBiomesView>(window.Steps.SelectedContent);
    }

    [AvaloniaFact]
    public void Some_missing_planet_settings_ask_first()
    {
        (_, MainWindowViewModel shell) = ShowMainWindow();
        shell.BuildBiomes.Validation.ValidateOnNext = false;
        _project.Spawner.ValidStartPlanets.Add("Lush");
        _project.Spawner.UniversalTileTypes.Add(new TileTypeRow("Cave", 1));

        _dialogs.Answer(2); // cancel
        shell.SelectedStepIndex = 1;
        Dispatcher.UIThread.RunJobs();
        Assert.Equal("Fill In Missing Planet Settings?", _dialogs.Asked.Single().Title);
        Assert.Equal(0, shell.SelectedStepIndex);

        _dialogs.Answer(0); // fill in what's missing
        shell.SelectedStepIndex = 1;
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(1, shell.SelectedStepIndex);
        Assert.Equal("Cave", _project.Spawner.UniversalTileTypes.Single().Name); // kept
    }

    [AvaloniaFact]
    public void In_step_2_Ctrl_Z_undoes_step_2s_changes_and_Back_goes_to_step_1()
    {
        (MainWindow window, MainWindowViewModel shell) = ShowMainWindow();
        shell.BuildBiomes.Validation.ValidateOnNext = false;
        shell.SelectedStepIndex = 1;
        Dispatcher.UIThread.RunJobs();
        shell.PlaceOnPlanets.AddAllCommand.Execute(null);

        window.KeyPressQwerty(PhysicalKey.Z, RawInputModifiers.Control);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal("Undid: Add all biomes to all planet types.", _status.Message);
        Assert.Equal(2, _project.Biomes.Count);

        shell.PlaceOnPlanets.BackCommand.Execute(null);
        Assert.Equal(0, shell.SelectedStepIndex);
    }

    [Fact]
    public void Every_part_tagged_for_help_has_a_help_text()
    {
        string view = File.ReadAllText(RepoFiles.PathOf("src", "Plumgen.App", "PlaceOnPlanets", "PlaceOnPlanetsView.axaml"));

        string[] keys = Regex.Matches(view, "Tag=\"help:([a-z]+)\"").Select(match => match.Groups[1].Value).Distinct().ToArray();

        Assert.True(keys.Length > 15);
        Assert.All(keys, key => Assert.NotNull(PlaceOnPlanetsHelp.For(key)));
    }
}
