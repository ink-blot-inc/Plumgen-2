using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Plumgen.App.BuildBiomes;
using Plumgen.App.Shell;
using Plumgen.Core;
using Plumgen.Core.Biomes;
using Plumgen.GameFiles;
using Plumgen.GameFiles.Tests;

namespace Plumgen.App.Tests.BuildBiomes;

/// <summary>the biome editor's panels: 1 biomes, 2 props, 3 attributes, 4 edit value.</summary>
public class BiomeEditorTests : IDisposable
{
    private const string LargeRock = "MODELS/PLANETS/BIOMES/BARREN/ROCKS/LARGEROCK.SCENE.MBIN";
    private const string Grass = "MODELS/PLANETS/BIOMES/LUSH/GRASS/BUBBLEGRASS.SCENE.MBIN";

    private readonly TemporaryFolder _appFolder = new();
    private readonly Project _project = new();
    private readonly StatusBarViewModel _status = new();

    public BiomeEditorTests()
    {
        var biome = new Biome("Biomes/Barren/Barrenobjectsfull");
        biome.Landmarks.Add(new Prop { ModelPath = LargeRock, Placement = "ROCKCLUMP", MaxScale = 1.5, MaxAngle = 40 });
        biome.DetailObjects.Add(new Prop { ModelPath = Grass, Placement = "GRASSCLUMP", MaxScale = 0.8 });
        _project.Biomes.Add(biome);
        _project.Biomes.Add(new Biome("Biomes/Lush/Lushobjectsfull"));
    }

    public void Dispose()
    {
        _appFolder.Dispose();
        GC.SuppressFinalize(this);
    }

    private Biome Barren => _project.Biomes[0];

    private BuildBiomesViewModel NewEditor() => new(_project, new AppFolders(_appFolder.Path), _status, new FakeDialogs());

    private static PropListViewModel List(BuildBiomesViewModel editor, PropCategory category) =>
        editor.PropLists.Single(list => list.Category == category);

    private static void SelectAttribute(BuildBiomesViewModel editor, string name) =>
        editor.Editor.SelectedAttribute = editor.Editor.Attributes.Single(row => row.Name == name);

    [AvaloniaFact]
    public void The_first_biome_is_selected_and_its_props_are_shown_in_4_lists()
    {
        BuildBiomesViewModel editor = NewEditor();

        Assert.Equal(2, editor.Biomes.Rows.Count);
        Assert.Same(Barren, editor.Biomes.SelectedBiome);
        Assert.Equal(["Distant Objects (0)", "Landmarks (1)", "Objects (0)", "Detail Objects (1)"], editor.PropLists.Select(l => l.Header));
        Assert.Equal("Rocks / LARGEROCK", List(editor, PropCategory.Landmarks).Rows[0].Label);
        Assert.False(editor.Editor.HasProp);
    }

    [AvaloniaFact]
    public void Selecting_a_prop_shows_its_attributes_and_clears_the_other_lists()
    {
        BuildBiomesViewModel editor = NewEditor();
        PropListViewModel landmarks = List(editor, PropCategory.Landmarks);
        PropListViewModel detail = List(editor, PropCategory.DetailObjects);

        landmarks.SelectedRow = landmarks.Rows[0];
        Assert.True(editor.Editor.HasProp);
        Assert.Equal(26, editor.Editor.Attributes.Count);
        Assert.Equal("1.5", editor.Editor.Attributes.Single(a => a.Name == "MaxScale").Value);

        SelectAttribute(editor, "MaxScale");
        detail.SelectedRow = detail.Rows[0];

        Assert.Null(landmarks.SelectedRow);
        // the same attribute stays selected, so you can compare it across props
        Assert.Equal("MaxScale", editor.Editor.SelectedAttribute?.Name);
        Assert.Equal("0.8", editor.Editor.EditText);
    }

    [AvaloniaFact]
    public void Selecting_another_biome_clears_the_attributes()
    {
        BuildBiomesViewModel editor = NewEditor();
        PropListViewModel landmarks = List(editor, PropCategory.Landmarks);
        landmarks.SelectedRow = landmarks.Rows[0];

        editor.Biomes.SelectedRow = editor.Biomes.Rows[1];

        Assert.False(editor.Editor.HasProp);
        Assert.Empty(editor.Editor.Attributes);
        Assert.All(editor.PropLists, list => Assert.Empty(list.Rows));
    }

    [AvaloniaFact]
    public void Saving_a_valid_value_changes_the_prop_and_says_so()
    {
        BuildBiomesViewModel editor = NewEditor();
        PropListViewModel landmarks = List(editor, PropCategory.Landmarks);
        landmarks.SelectedRow = landmarks.Rows[0];
        SelectAttribute(editor, "MaxScale");

        editor.Editor.EditText = "4*2";
        editor.Editor.SaveCommand.Execute(null);

        Assert.Equal(8, Barren.Landmarks[0].MaxScale);
        Assert.Equal(40, Barren.Landmarks[0].MaxAngle);           // nothing else changed
        Assert.Equal("8", editor.Editor.EditText);
        Assert.Equal("8", editor.Editor.SelectedAttribute?.Value);
        Assert.Same(Barren.Landmarks[0], landmarks.Rows[0].Prop); // the row shows the new prop...
        Assert.Same(landmarks.Rows[0], landmarks.SelectedRow);    // ...and stays selected
        Assert.Equal("Saved MaxScale = 8 on Rocks / LARGEROCK.", _status.Message);
        Assert.False(_status.IsError);
    }

    [AvaloniaFact]
    public void An_invalid_value_shows_an_error_and_changes_nothing()
    {
        BuildBiomesViewModel editor = NewEditor();
        PropListViewModel landmarks = List(editor, PropCategory.Landmarks);
        landmarks.SelectedRow = landmarks.Rows[0];
        SelectAttribute(editor, "MaxAngle");

        editor.Editor.EditText = "0.5";
        editor.Editor.SaveCommand.Execute(null);

        Assert.Equal(40, Barren.Landmarks[0].MaxAngle);
        Assert.True(_status.IsError);
        Assert.Contains("must be a whole number", _status.Message);
    }

    [AvaloniaFact]
    public void Attributes_picked_from_lists_cant_be_typed()
    {
        BuildBiomesViewModel editor = NewEditor();
        PropListViewModel landmarks = List(editor, PropCategory.Landmarks);
        landmarks.SelectedRow = landmarks.Rows[0];

        SelectAttribute(editor, "Placement");

        Assert.False(editor.Editor.CanType);
        Assert.False(editor.Editor.SaveCommand.CanExecute(null));
        Assert.False(editor.Editor.NudgeUpCommand.CanExecute(null));
    }

    [AvaloniaFact]
    public void Nudging_changes_the_text_but_saves_only_on_Save()
    {
        BuildBiomesViewModel editor = NewEditor();
        PropListViewModel landmarks = List(editor, PropCategory.Landmarks);
        landmarks.SelectedRow = landmarks.Rows[0];
        SelectAttribute(editor, "MaxScale");

        editor.Editor.NudgeUpCommand.Execute(null);
        Assert.Equal("1.6", editor.Editor.EditText);
        Assert.Equal(1.5, Barren.Landmarks[0].MaxScale);

        editor.Editor.NudgeDownCommand.Execute(null);
        editor.Editor.NudgeDownCommand.Execute(null);
        Assert.Equal("1.4", editor.Editor.EditText);
    }

    [AvaloniaFact]
    public void Up_past_a_whole_number_keeps_stepping_by_the_decimal_like_the_Python_app()
    {
        BuildBiomesViewModel editor = NewEditor();
        PropListViewModel landmarks = List(editor, PropCategory.Landmarks);
        landmarks.SelectedRow = landmarks.Rows[0];
        SelectAttribute(editor, "MaxScale");
        editor.Editor.EditText = "1.9";
        editor.Editor.SaveCommand.Execute(null);

        editor.Editor.NudgeUpCommand.Execute(null);
        Assert.Equal("2.0", editor.Editor.EditText); // not "2": the next press would add 1
        editor.Editor.SaveCommand.Execute(null);
        Assert.Equal("2.0", editor.Editor.EditText); // saving must preserve this behaviour.
        editor.Editor.NudgeUpCommand.Execute(null);

        Assert.Equal("2.1", editor.Editor.EditText);
        Assert.Equal(2, Barren.Landmarks[0].MaxScale);
    }

    [AvaloniaFact]
    public void In_the_window_Up_and_Enter_in_the_value_box_change_the_value()
    {
        var window = new MainWindow { DataContext = new MainWindowViewModel(_project, new AppFolders(_appFolder.Path), _status, new FakeDialogs()) };
        window.Show();
        BuildBiomesView tab = Assert.IsType<BuildBiomesView>(window.Steps.SelectedContent);
        var editor = (BuildBiomesViewModel)tab.DataContext!;
        PropListViewModel landmarks = List(editor, PropCategory.Landmarks);
        landmarks.SelectedRow = landmarks.Rows[0];
        SelectAttribute(editor, "MaxAngle");
        Dispatcher.UIThread.RunJobs();

        tab.ValueBox.Focus();
        window.KeyPressQwerty(PhysicalKey.ArrowUp, RawInputModifiers.None);
        window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(41, Barren.Landmarks[0].MaxAngle);
        Assert.Equal("41", tab.ValueBox.Text);
        Assert.Equal(26, tab.AttributeList.ItemCount);
    }
}
