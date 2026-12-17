using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Plumgen.App.BuildBiomes;
using Plumgen.App.Shell;
using Plumgen.Core;
using Plumgen.Core.Biomes;
using Plumgen.Core.Planets;
using Plumgen.GameFiles;
using Plumgen.GameFiles.Tests;

namespace Plumgen.App.Tests.BuildBiomes;

/// <summary>undo and redo in the biome editor.</summary>
public class UndoTests : IDisposable
{
    private const string Rock = "MODELS/PLANETS/BIOMES/BARREN/ROCKS/LARGEROCK.SCENE.MBIN";
    private const string Grass = "MODELS/PLANETS/BIOMES/COMMON/GRASS/NEWCROSSGRASS.SCENE.MBIN";

    private readonly TemporaryFolder _appFolder = new();
    private readonly Project _project = new();
    private readonly StatusBarViewModel _status = new();
    private readonly FakeDialogs _dialogs = new();

    public UndoTests()
    {
        foreach (string name in new[] { "Biomes/Barren/Barren 1", "Biomes/Barren/Barren 2" })
        {
            var biome = new Biome(name);
            biome.Landmarks.Add(new Prop { ModelPath = Rock, Placement = "ROCKCLUMP", MaxScale = 1.5 });
            biome.Landmarks.Add(new Prop { ModelPath = Grass, Placement = "GRASS", MaxScale = 0.8 });
            _project.Biomes.Add(biome);
        }
    }

    public void Dispose()
    {
        _appFolder.Dispose();
        GC.SuppressFinalize(this);
    }

    private Biome First => _project.Biomes[0];

    private BuildBiomesViewModel NewTab() => new(_project, new AppFolders(_appFolder.Path), _status, _dialogs);

    private static PropListViewModel Landmarks(BuildBiomesViewModel tab) =>
        tab.PropLists.Single(list => list.Category == PropCategory.Landmarks);

    private static void EditMaxScale(BuildBiomesViewModel tab, int prop, string value)
    {
        Landmarks(tab).SelectedRow = Landmarks(tab).Rows[prop];
        tab.Editor.SelectedAttribute = tab.Editor.Attributes.Single(row => row.Name == "MaxScale");
        tab.Editor.EditText = value;
        tab.Editor.SaveCommand.Execute(null);
    }

    [AvaloniaFact]
    public void Undo_restores_an_edited_value_and_selects_it_again_redo_does_it_again()
    {
        BuildBiomesViewModel tab = NewTab();
        Assert.False(tab.UndoCommand.CanExecute(null));
        EditMaxScale(tab, prop: 1, "4");
        Assert.Equal("\u21B6 Undo: Edit MaxScale", tab.UndoLabel);
        Landmarks(tab).SelectedRow = Landmarks(tab).Rows[0]; // something else selected meanwhile

        tab.UndoCommand.Execute(null);

        Assert.Equal(0.8, First.Landmarks[1].MaxScale);
        Assert.Same(Landmarks(tab).Rows[1], Landmarks(tab).SelectedRow);
        Assert.Equal("MaxScale", tab.Editor.SelectedAttribute?.Name);
        Assert.Equal("0.8", tab.Editor.EditText);
        Assert.Equal("Undid: Edit MaxScale.", _status.Message);
        Assert.Equal("\u21B7 Redo: Edit MaxScale", tab.RedoLabel);

        tab.RedoCommand.Execute(null);

        Assert.Equal(4, First.Landmarks[1].MaxScale);
        Assert.Equal("4", tab.Editor.EditText);
        Assert.Equal("Redid: Edit MaxScale.", _status.Message);
    }

    [AvaloniaFact]
    public void Model_placement_and_prop_changes_are_undone_one_step_at_a_time()
    {
        BuildBiomesViewModel tab = NewTab();
        Landmarks(tab).SelectedRow = Landmarks(tab).Rows[0];
        tab.Editor.Placements.SelectedPlacement = "FOREST";
        tab.Editor.Placements.UseCommand.Execute(null);
        tab.DuplicatePropCommand.Execute(null);
        tab.DeletePropCommand.Execute(null);

        tab.UndoCommand.Execute(null);
        Assert.Equal(3, First.Landmarks.Count);
        Assert.Equal("Undid: Delete Landmark.", _status.Message);
        tab.UndoCommand.Execute(null);
        Assert.Equal(2, First.Landmarks.Count);
        Assert.Equal("2 props", tab.Biomes.SelectedRow?.PropCountText);
        tab.UndoCommand.Execute(null);
        Assert.Equal("ROCKCLUMP", First.Landmarks[0].Placement);
        Assert.False(tab.UndoCommand.CanExecute(null));
    }

    [AvaloniaFact]
    public void A_deleted_biome_comes_back_in_its_place_and_is_selected()
    {
        BuildBiomesViewModel tab = NewTab();
        Biome deleted = First;

        tab.Biomes.DeleteCommand.Execute(null);
        tab.UndoCommand.Execute(null);

        Assert.Same(deleted, _project.Biomes[0]);
        Assert.Same(deleted, tab.Biomes.SelectedBiome);
        Assert.Equal(2, Landmarks(tab).Rows.Count);
    }

    [AvaloniaFact]
    public async Task Undoing_a_rename_also_undoes_it_in_the_Biome_Spawner()
    {
        var row = new TileTypeRow("Grass", 1);
        row.ObjectFiles.Add(SpawnerReferences.PathOf("Biomes/Barren/Barren 1"));
        _project.Spawner.UniversalTileTypes.Add(row);
        BuildBiomesViewModel tab = NewTab();
        _dialogs.Answer(0); // rename everywhere

        tab.Biomes.RenameText = "Biomes/Barren/Meadow";
        await tab.Biomes.RenameCommand.ExecuteAsync(null);
        tab.UndoCommand.Execute(null);

        Assert.Equal("Biomes/Barren/Barren 1", First.Name);
        Assert.Equal("Biomes/Barren/Barren 1", tab.Biomes.SelectedRow?.Name);
        Assert.Equal(SpawnerReferences.PathOf("Biomes/Barren/Barren 1"), _project.Spawner.UniversalTileTypes[0].ObjectFiles[0]);
    }

    [AvaloniaFact]
    public void In_the_window_Ctrl_Z_undoes_and_Ctrl_Y_redoes()
    {
        var window = new MainWindow { DataContext = new MainWindowViewModel(_project, new AppFolders(_appFolder.Path), _status, _dialogs) };
        window.Show();
        BuildBiomesView view = Assert.IsType<BuildBiomesView>(window.Steps.SelectedContent);
        var tab = (BuildBiomesViewModel)view.DataContext!;
        EditMaxScale(tab, prop: 0, "3");
        Dispatcher.UIThread.RunJobs();

        // like after clicking a biome (not a text box: those keep ctrl+z for their own text)
        Assert.True(view.BiomeList.ContainerFromIndex(0)?.Focus());
        window.KeyPressQwerty(PhysicalKey.Z, RawInputModifiers.Control);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(1.5, First.Landmarks[0].MaxScale);
        Assert.True(view.RedoButton.IsVisible);

        window.KeyPressQwerty(PhysicalKey.Y, RawInputModifiers.Control);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(3, First.Landmarks[0].MaxScale);
    }
}
