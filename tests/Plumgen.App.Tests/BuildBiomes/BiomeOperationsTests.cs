using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Plumgen.App.BuildBiomes;
using Plumgen.App.Dialogs;
using Plumgen.App.Shell;
using Plumgen.Core;
using Plumgen.Core.Biomes;
using Plumgen.Core.Planets;
using Plumgen.GameFiles;
using Plumgen.GameFiles.Tests;

namespace Plumgen.App.Tests.BuildBiomes;

/// <summary>panel 1 (search, rename, delete, duplicate) and deleting/duplicating props.</summary>
public class BiomeOperationsTests : IDisposable
{
    private const string Volcano = "MODELS/PLANETS/BIOMES/LAVA/LARGEPROPS/LARGEVOLCANO.SCENE.MBIN";
    private const string Rock = "MODELS/PLANETS/BIOMES/BARREN/ROCKS/LARGEROCK.SCENE.MBIN";
    private const string Grass = "MODELS/PLANETS/BIOMES/COMMON/GRASS/NEWCROSSGRASS.SCENE.MBIN";

    private readonly TemporaryFolder _appFolder = new();
    private readonly Project _project = new();
    private readonly StatusBarViewModel _status = new();
    private readonly FakeDialogs _dialogs = new();

    public BiomeOperationsTests()
    {
        _project.Biomes.Add(NewBiome("Biomes/Barren/Barren 1", Rock, Grass));
        _project.Biomes.Add(NewBiome("Biomes/Lava/Lava 1", Volcano));
        _project.Biomes.Add(NewBiome("Biomes/Lava/Lava 2", Rock, Volcano));
    }

    public void Dispose()
    {
        _appFolder.Dispose();
        GC.SuppressFinalize(this);
    }

    private static Biome NewBiome(string name, params string[] landmarks)
    {
        var biome = new Biome(name);
        biome.Landmarks.AddRange(landmarks.Select(model => new Prop { ModelPath = model, Placement = "ROCKCLUMP" }));
        return biome;
    }

    private BuildBiomesViewModel NewTab() => new(_project, new AppFolders(_appFolder.Path), _status, _dialogs);

    private static PropListViewModel Landmarks(BuildBiomesViewModel tab) =>
        tab.PropLists.Single(list => list.Category == PropCategory.Landmarks);

    // search

    [AvaloniaFact]
    public void Search_shows_only_biomes_with_a_matching_prop_and_keeps_the_selected_one_dimmed()
    {
        BiomeListViewModel biomes = NewTab().Biomes; // barren 1 is selected

        biomes.SearchText = "volcano";

        Assert.Equal(["Biomes/Barren/Barren 1", "Biomes/Lava/Lava 1", "Biomes/Lava/Lava 2"], biomes.Rows.Select(row => row.Name));
        Assert.Equal([true, false, false], biomes.Rows.Select(row => row.IsDimmed));
        Assert.Equal("Found 'volcano' in 2 of 3 biomes. Press Enter for the next match.", _status.Message);

        biomes.SelectedRow = biomes.Rows[1];
        biomes.SearchText = "volcano "; // the dimmed biome goes once another one is selected
        Assert.Equal(["Biomes/Lava/Lava 1", "Biomes/Lava/Lava 2"], biomes.Rows.Select(row => row.Name));

        biomes.SearchText = "";
        Assert.Equal(3, biomes.Rows.Count);
    }

    [AvaloniaFact]
    public void Searching_keeps_the_selected_prop()
    {
        BuildBiomesViewModel tab = NewTab();
        Landmarks(tab).SelectedRow = Landmarks(tab).Rows[1];

        tab.Biomes.SearchText = "grass";

        Assert.Same(Landmarks(tab).Rows[1], Landmarks(tab).SelectedRow);
        Assert.True(tab.Editor.HasProp);
    }

    [AvaloniaFact]
    public void In_the_window_typing_a_search_keeps_the_selected_biome_and_prop()
    {
        var window = new MainWindow { DataContext = new MainWindowViewModel(_project, new AppFolders(_appFolder.Path), _status, _dialogs) };
        window.Show();
        BuildBiomesView view = Assert.IsType<BuildBiomesView>(window.Steps.SelectedContent);
        var tab = (BuildBiomesViewModel)view.DataContext!;
        Landmarks(tab).SelectedRow = Landmarks(tab).Rows[1];
        Dispatcher.UIThread.RunJobs();

        view.SearchBox.Text = "grass"; // rebuilding the list temporarily clears selection.
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(1, view.BiomeList.ItemCount);
        Assert.Same(tab.Biomes.SelectedRow, view.BiomeList.SelectedItem);
        Assert.Same(Landmarks(tab).Rows[1], Landmarks(tab).SelectedRow);
        Assert.True(tab.Editor.HasProp);
    }

    [AvaloniaFact]
    public void Enter_in_the_search_box_selects_the_next_match_and_its_first_matching_prop()
    {
        BuildBiomesViewModel tab = NewTab();
        tab.Biomes.SearchText = "volcano";

        tab.Biomes.NextMatchCommand.Execute(null);
        Assert.Equal("Biomes/Lava/Lava 1", tab.Biomes.SelectedBiome?.Name);
        Assert.Same(Landmarks(tab).Rows[0], Landmarks(tab).SelectedRow);

        tab.Biomes.NextMatchCommand.Execute(null);
        Assert.Equal("Biomes/Lava/Lava 2", tab.Biomes.SelectedBiome?.Name);
        Assert.Same(Landmarks(tab).Rows[1], Landmarks(tab).SelectedRow); // the volcano, not the rock before it
        Assert.Equal("'volcano' in Biomes/Lava/Lava 2. Press Enter for the next match.", _status.Message);

        tab.Biomes.NextMatchCommand.Execute(null); // back to the first one
        Assert.Equal("Biomes/Lava/Lava 1", tab.Biomes.SelectedBiome?.Name);
    }

    // rename

    [AvaloniaFact]
    public async Task Rename_changes_the_name_and_removes_characters_that_arent_allowed()
    {
        BiomeListViewModel biomes = NewTab().Biomes;

        biomes.RenameText = "Biomes/Barren/Dusty?! Plains";
        await biomes.RenameCommand.ExecuteAsync(null);

        Assert.Equal("Biomes/Barren/Dusty Plains", _project.Biomes[0].Name);
        Assert.Equal("Biomes/Barren/Dusty Plains", biomes.SelectedRow?.Name);
        Assert.Equal("Biomes/Barren/Dusty Plains", biomes.RenameText);
        Assert.StartsWith("Renamed to 'Biomes/Barren/Dusty Plains' (removed characters", _status.Message);
        Assert.Empty(_dialogs.Asked); // an unplaced biome has no references to update.
    }

    [AvaloniaTheory]
    [InlineData("Biomes/Lava/Lava 1", "Another biome is already called")]
    [InlineData("BIOMES/LAVA/LAVA_1", "Another biome is already called")] // the same file in the game
    [InlineData("?!", "Type the new name")]
    public async Task Rename_refuses_names_that_cant_be_used(string typed, string reason)
    {
        BiomeListViewModel biomes = NewTab().Biomes;

        biomes.RenameText = typed;
        await biomes.RenameCommand.ExecuteAsync(null);

        Assert.Equal("Biomes/Barren/Barren 1", _project.Biomes[0].Name);
        Assert.True(_status.IsError);
        Assert.Contains(reason, _status.Message);
    }

    [AvaloniaTheory]
    [InlineData(0, "Biomes/Barren/Meadow")]      // rename everywhere
    [InlineData(1, "Biomes/Barren/Barren 1")]    // only rename here
    public async Task Rename_asks_whether_to_rename_in_the_Biome_Spawner_too(int answer, string nameInSpawner)
    {
        var row = new TileTypeRow("Grass", 1);
        row.ObjectFiles.Add(SpawnerReferences.PathOf("Biomes/Barren/Barren 1"));
        _project.Spawner.UniversalTileTypes.Add(row);
        BiomeListViewModel biomes = NewTab().Biomes;
        _dialogs.Answer(answer);

        biomes.RenameText = "Biomes/Barren/Meadow";
        await biomes.RenameCommand.ExecuteAsync(null);

        Assert.Equal("Biomes/Barren/Meadow", _project.Biomes[0].Name);
        Assert.Equal(SpawnerReferences.PathOf(nameInSpawner), row.ObjectFiles[0]);
        Question question = Assert.Single(_dialogs.Asked);
        Assert.Contains("Universal Tile Types: 1 time", question.Message);
    }

    [AvaloniaFact]
    public async Task Closing_the_spawner_question_cancels_the_rename()
    {
        var row = new TileTypeRow("Grass", 1);
        row.ObjectFiles.Add(SpawnerReferences.PathOf("Biomes/Barren/Barren 1"));
        _project.Spawner.UniversalTileTypes.Add(row);
        BiomeListViewModel biomes = NewTab().Biomes;

        biomes.RenameText = "Biomes/Barren/Meadow";
        await biomes.RenameCommand.ExecuteAsync(null); // no prepared answer: the window was closed

        Assert.Equal("Biomes/Barren/Barren 1", _project.Biomes[0].Name);
        Assert.Equal("Rename cancelled.", _status.Message);
    }

    [AvaloniaFact]
    public async Task Dont_ask_again_remembers_the_answer()
    {
        var row = new TileTypeRow("Grass", 1);
        row.ObjectFiles.AddRange([SpawnerReferences.PathOf("Biomes/Barren/Barren 1"), SpawnerReferences.PathOf("Biomes/Lava/Lava 1")]);
        _project.Spawner.UniversalTileTypes.Add(row);
        BuildBiomesViewModel tab = NewTab();
        _dialogs.Answer(0, isChecked: true);

        tab.Biomes.RenameText = "Biomes/Barren/Meadow";
        await tab.Biomes.RenameCommand.ExecuteAsync(null);
        tab.Biomes.SelectedRow = tab.Biomes.Rows[1];
        tab.Biomes.RenameText = "Biomes/Lava/Ash";
        await tab.Biomes.RenameCommand.ExecuteAsync(null);

        Assert.Single(_dialogs.Asked);
        Assert.Equal([SpawnerReferences.PathOf("Biomes/Barren/Meadow"), SpawnerReferences.PathOf("Biomes/Lava/Ash")], row.ObjectFiles);
    }

    // delete, duplicate

    [AvaloniaFact]
    public void Delete_removes_the_selected_biome()
    {
        BuildBiomesViewModel tab = NewTab();

        tab.Biomes.DeleteCommand.Execute(null);

        Assert.Equal(["Biomes/Lava/Lava 1", "Biomes/Lava/Lava 2"], _project.Biomes.Select(biome => biome.Name));
        Assert.Null(tab.Biomes.SelectedRow);
        Assert.False(tab.Biomes.DeleteCommand.CanExecute(null));
        Assert.All(tab.PropLists, list => Assert.Empty(list.Rows));
        Assert.Equal("Deleted 'Biomes/Barren/Barren 1'.", _status.Message);
    }

    [AvaloniaFact]
    public void Duplicate_adds_a_copy_at_the_end_and_selects_it()
    {
        BuildBiomesViewModel tab = NewTab();

        tab.Biomes.DuplicateCommand.Execute(null);
        tab.Biomes.SelectedRow = tab.Biomes.Rows[0];
        tab.Biomes.DuplicateCommand.Execute(null);

        Assert.Equal(["Biomes/Barren/Barren 1_Copy", "Biomes/Barren/Barren 1_Copy_1"], _project.Biomes.Skip(3).Select(biome => biome.Name));
        Assert.Equal("Biomes/Barren/Barren 1_Copy_1", tab.Biomes.SelectedBiome?.Name);
        Assert.Equal(_project.Biomes[0].Landmarks, _project.Biomes[4].Landmarks);
        Assert.Equal(2, Landmarks(tab).Rows.Count);
    }

    [AvaloniaFact]
    public void Props_can_be_duplicated_and_deleted()
    {
        BuildBiomesViewModel tab = NewTab();
        Assert.False(tab.DeletePropCommand.CanExecute(null));
        Landmarks(tab).SelectedRow = Landmarks(tab).Rows[0];

        tab.DuplicatePropCommand.Execute(null);
        Assert.Equal([Rock, Grass, Rock], _project.Biomes[0].Landmarks.Select(prop => prop.ModelPath));
        Assert.Same(Landmarks(tab).Rows[2], Landmarks(tab).SelectedRow);
        Assert.Equal("3 props", tab.Biomes.SelectedRow?.PropCountText);
        Assert.Equal("Duplicated Landmark 'Rocks / LARGEROCK' (the copy is at the end of its list, selected).", _status.Message);

        Landmarks(tab).SelectedRow = Landmarks(tab).Rows[1];
        tab.DeletePropCommand.Execute(null);
        Assert.Equal([Rock, Rock], _project.Biomes[0].Landmarks.Select(prop => prop.ModelPath));
        Assert.Null(Landmarks(tab).SelectedRow);
        Assert.False(tab.Editor.HasProp);
        Assert.False(tab.DeletePropCommand.CanExecute(null));
        Assert.Equal("2 props", tab.Biomes.SelectedRow?.PropCountText);
        Assert.Equal("Deleted Landmark 'Grass / NEWCROSSGRASS'.", _status.Message);
    }
}
