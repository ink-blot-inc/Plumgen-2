using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Plumgen.App.BuildBiomes;
using Plumgen.App.Shell;
using Plumgen.Core;
using Plumgen.Core.Biomes;
using Plumgen.GameFiles;
using Plumgen.GameFiles.Tests;

namespace Plumgen.App.Tests.BuildBiomes;

/// <summary>keyboard shortcuts, pressed in the real window (without a screen).</summary>
public class ShortcutTests : IDisposable
{
    private readonly TemporaryFolder _appFolder = new();
    private readonly Project _project = new();
    private readonly StatusBarViewModel _status = new();
    private readonly FakeDialogs _dialogs = new();
    private readonly MainWindow _window;
    private readonly BuildBiomesView _view;
    private readonly BuildBiomesViewModel _tab;

    public ShortcutTests()
    {
        foreach (string name in new[] { "Biomes/Barren/Barren 1", "Biomes/Barren/Barren 2" })
        {
            var biome = new Biome(name);
            biome.Landmarks.Add(new Prop { ModelPath = "MODELS/PLANETS/BIOMES/BARREN/ROCKS/LARGEROCK.SCENE.MBIN", Placement = "ROCKCLUMP" });
            _project.Biomes.Add(biome);
        }
        _window = new MainWindow { DataContext = new MainWindowViewModel(_project, new AppFolders(_appFolder.Path), _status, _dialogs) };
        _window.Show();
        _view = Assert.IsType<BuildBiomesView>(_window.Steps.SelectedContent);
        _tab = (BuildBiomesViewModel)_view.DataContext!;
        Dispatcher.UIThread.RunJobs();
    }

    public void Dispose()
    {
        _window.Close();
        _appFolder.Dispose();
        GC.SuppressFinalize(this);
    }

    private void Press(PhysicalKey key, RawInputModifiers modifiers = RawInputModifiers.None)
    {
        _window.KeyPressQwerty(key, modifiers);
        Dispatcher.UIThread.RunJobs();
    }

    private void FocusFirstBiomeRow()
    {
        _view.BiomeList.ContainerFromIndex(0)?.Focus();
        Dispatcher.UIThread.RunJobs();
    }

    [AvaloniaFact]
    public void Ctrl_D_duplicates_the_selected_biome_wherever_the_focus_is()
    {
        Press(PhysicalKey.D, RawInputModifiers.Control); // nothing focused yet

        Assert.Equal("Biomes/Barren/Barren 1_Copy", _project.Biomes[^1].Name);
        Assert.Equal("Biomes/Barren/Barren 1_Copy", _tab.Biomes.SelectedBiome?.Name);
    }

    [AvaloniaFact]
    public void Delete_in_the_biome_list_deletes_the_biome_and_Ctrl_Z_brings_it_back()
    {
        FocusFirstBiomeRow();

        Press(PhysicalKey.Delete);
        Assert.Single(_project.Biomes);

        Press(PhysicalKey.Z, RawInputModifiers.Control);
        Assert.Equal(2, _project.Biomes.Count);
    }

    [AvaloniaFact]
    public void Delete_in_a_prop_list_deletes_the_selected_prop()
    {
        PropListViewModel landmarks = _tab.PropLists.Single(list => list.Category == PropCategory.Landmarks);
        landmarks.SelectedRow = landmarks.Rows[0];
        Dispatcher.UIThread.RunJobs();
        ListBox landmarkList = _view.PropLists.GetVisualDescendants().OfType<ListBox>().ElementAt(1); // 2nd list: landmarks
        landmarkList.ContainerFromIndex(0)?.Focus();
        Dispatcher.UIThread.RunJobs();

        Press(PhysicalKey.Delete);

        Assert.Empty(_project.Biomes[0].Landmarks);
        Assert.Equal("Deleted Landmark 'Rocks / LARGEROCK'.", _status.Message);
    }

    [AvaloniaFact]
    public void F2_puts_the_focus_in_the_rename_box_with_the_name_selected()
    {
        FocusFirstBiomeRow();

        Press(PhysicalKey.F2);

        Assert.True(_view.RenameBox.IsFocused);
        Assert.Equal("Biomes/Barren/Barren 1".Length, _view.RenameBox.SelectionEnd - _view.RenameBox.SelectionStart);
    }

    [AvaloniaFact]
    public void Ctrl_F_puts_the_focus_in_the_search_box()
    {
        Press(PhysicalKey.F, RawInputModifiers.Control);

        Assert.True(_view.SearchBox.IsFocused);
    }

    [AvaloniaFact]
    public void Step_1_shortcuts_do_nothing_in_the_other_steps()
    {
        _tab.Validation.ValidateOnNext = false; // step 2 opens without asking
        _window.Steps.SelectedIndex = 1;
        Dispatcher.UIThread.RunJobs();
        Assert.IsType<Plumgen.App.PlaceOnPlanets.PlaceOnPlanetsView>(_window.Steps.SelectedContent);

        Press(PhysicalKey.D, RawInputModifiers.Control);

        Assert.Equal(2, _project.Biomes.Count);
    }
}
