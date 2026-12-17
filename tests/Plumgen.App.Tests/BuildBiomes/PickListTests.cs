using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Plumgen.App.BuildBiomes;
using Plumgen.App.Shell;
using Plumgen.Core;
using Plumgen.Core.Biomes;
using Plumgen.Core.GameData;
using Plumgen.GameFiles;
using Plumgen.GameFiles.Tests;

namespace Plumgen.App.Tests.BuildBiomes;

/// <summary>the models, placement and suggested props lists, and the biome template choice.</summary>
public class PickListTests : IDisposable
{
    private const string Cactus = "MODELS/PLANETS/BIOMES/BARREN/PLANTS/MEDIUMCACTUS.SCENE.MBIN";
    private const string Hive = "MODELS/PLANETS/BIOMES/BARREN/HQ/LARGEHIVE.SCENE.MBIN";

    // a tiny biome template: two cactus props (landmarks, objects) and a hive (landmarks)
    private const string TemplateCsv =
        "Type,Filename,Placement,MinHeight,MaxHeight,MinAngle,MaxAngle,MinScale,MaxScale,MinScaleY,MaxScaleY,PatchEdgeScaling,MaxXZRotation,MaxYRotation,MaxRaise,MaxLower,DestroyedByPlayerShip,DestroyedByTerrainEdit,IsFloatingIsland,CreaturesCanEat,Coverage,FlatDensity,SlopeDensity,SlopeMultiplier,DrawDistance\n" +
        $"Instanced,{Cactus},FLORACLUMP,-1,128,0,40,0.7,0.9,1,1,0,6,180,0,0,TRUE,TRUE,FALSE,FALSE,0.2,0.05,0.05,1,Landmarks\n" +
        $"Instanced,{Cactus},GRASSCLUMP,-1,128,0,35,0.4,1.8,1,1,0,4,180,0,0,TRUE,TRUE,FALSE,FALSE,0.23,0.03,0.03,1,Objects\n" +
        $"Instanced,{Hive},MYCLUMPX,-1,128,0,20,1,2,1,1,0,0,180,0,0,TRUE,TRUE,FALSE,FALSE,0.1,0.01,0.01,1,Landmarks\n";

    private readonly TemporaryFolder _appFolder = new();
    private readonly AppFolders _folders;
    private readonly Project _project = new();
    private readonly StatusBarViewModel _status = new();

    public PickListTests()
    {
        _folders = new AppFolders(_appFolder.Path);
        _folders.CreateMissingFolders();
        File.WriteAllText(Path.Combine(_folders.BiomeTemplates, "test.csv"), TemplateCsv);
        var biome = new Biome("Biomes/Barren/Barrenobjectsfull");
        biome.Landmarks.Add(new Prop { ModelPath = Cactus, Placement = "BARRENROCKCLUMP", MaxScale = 1.4 });
        _project.Biomes.Add(biome);
    }

    public void Dispose()
    {
        _appFolder.Dispose();
        GC.SuppressFinalize(this);
    }

    private Prop Cactus1 => _project.Biomes[0].Landmarks[0];

    // the biome editor with the cactus (landmarks, first prop) selected
    private BuildBiomesViewModel EditorWithPropSelected()
    {
        var editor = new BuildBiomesViewModel(_project, _folders, _status, new FakeDialogs());
        PropListViewModel landmarks = editor.PropLists.Single(list => list.Category == PropCategory.Landmarks);
        landmarks.SelectedRow = landmarks.Rows[0];
        return editor;
    }

    [AvaloniaFact]
    public void The_Models_list_shows_the_standard_models_of_the_props_list_once_each_with_its_model_selected()
    {
        PropEditorViewModel editor = EditorWithPropSelected().Editor;

        IReadOnlyList<string> standard = StandardLists.ModelsFor(PropCategory.Landmarks);
        Assert.Equal(standard.Distinct(), editor.Models.Models.Select(model => model.Path));
        Assert.Equal(Cactus, editor.Models.SelectedModel?.Path);
        Assert.Equal("Barren / Plants / MEDIUMCACTUS", editor.Models.SelectedModel?.Label);
        Assert.Equal("Models", editor.Models.Title);
    }

    [AvaloniaFact]
    public void Using_a_model_changes_only_the_model()
    {
        BuildBiomesViewModel tab = EditorWithPropSelected();
        PropEditorViewModel editor = tab.Editor;

        editor.Models.SelectedModel = editor.Models.Models.First(model => model.Path != Cactus);
        string chosen = editor.Models.SelectedModel.Path;
        editor.Models.UseCommand.Execute(null);

        Assert.Equal(chosen, Cactus1.ModelPath);
        Assert.Equal(1.4, Cactus1.MaxScale);
        Assert.Equal(chosen, editor.Attributes.Single(a => a.Name == "Filename").Value);
        Assert.Equal(ModelNames.Short(chosen), tab.PropLists.Single(l => l.Category == PropCategory.Landmarks).Rows[0].Label);
        Assert.StartsWith("Model changed to ", _status.Message);
    }

    [AvaloniaFact]
    public void Nothing_can_be_used_before_a_prop_is_selected()
    {
        var tab = new BuildBiomesViewModel(_project, _folders, _status, new FakeDialogs());
        tab.Biomes.SelectedRow = null;

        tab.Editor.Placements.SelectedPlacement = "FOREST";

        Assert.Empty(tab.Editor.Models.Models);
        Assert.False(tab.Editor.Models.UseCommand.CanExecute(null));
        Assert.False(tab.Editor.Placements.UseCommand.CanExecute(null));
        Assert.Contains("Coverage type", tab.Editor.Placements.Info); // but you can read what a placement does
    }

    [AvaloniaFact]
    public void Clicking_a_placement_shows_what_it_does_and_Use_gives_it_to_the_prop()
    {
        PropEditorViewModel editor = EditorWithPropSelected().Editor;
        Assert.Equal("BARRENROCKCLUMP", editor.Placements.SelectedPlacement);

        editor.Placements.SelectedPlacement = "BIGHAZCROP";
        Assert.Equal("BIGHAZCROP:\nCoverage type: GridPatch\nPatch size: 586\nRegion scale: 0.1", editor.Placements.Info);
        editor.Placements.UseCommand.Execute(null);

        Assert.Equal("BIGHAZCROP", Cactus1.Placement);
        Assert.Equal("Placement changed to BIGHAZCROP.", _status.Message);
    }

    [AvaloniaFact]
    public async Task Refresh_Suggested_Props_fills_every_props_suggestions_from_the_template()
    {
        BuildBiomesViewModel tab = EditorWithPropSelected();
        Assert.Equal("test.csv", tab.Template.SelectedTemplate);
        Assert.Empty(tab.Editor.Suggestions.Suggestions);
        Assert.Contains("Refresh Suggested Props", tab.Editor.Suggestions.Hint);

        await tab.Template.RefreshSuggestionsCommand.ExecuteAsync(null);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(2, Cactus1.Suggestions.Count);
        Assert.Equal("Suggested props refreshed from 'test.csv': 1 of 1 props have suggestions.", _status.Message);
        PropListViewModel landmarks = tab.PropLists.Single(l => l.Category == PropCategory.Landmarks);
        Assert.Equal("2 suggested", landmarks.Rows[0].SuggestionsText);
    }

    [AvaloniaFact]
    public async Task Using_a_suggestion_copies_all_its_settings_and_marks_it_current()
    {
        BuildBiomesViewModel tab = EditorWithPropSelected();
        await tab.Template.RefreshSuggestionsCommand.ExecuteAsync(null);
        PropListViewModel landmarks = tab.PropLists.Single(l => l.Category == PropCategory.Landmarks);
        landmarks.SelectedRow = landmarks.Rows[0];
        SuggestionPickerViewModel suggestions = tab.Editor.Suggestions;
        Assert.Equal(["#1  FLORACLUMP · scale 0.7–0.9 · coverage 0.2 · Landmarks", "#2  GRASSCLUMP · scale 0.4–1.8 · coverage 0.23 · Objects"],
            suggestions.Suggestions.Select(row => row.Label));
        Assert.Null(suggestions.SelectedSuggestion); // the prop matches none of them yet

        suggestions.SelectedSuggestion = suggestions.Suggestions[1];
        suggestions.UseCommand.Execute(null);

        Assert.Equal("GRASSCLUMP", Cactus1.Placement);
        Assert.Equal(1.8, Cactus1.MaxScale);
        Assert.Equal(PropCategory.Objects, Cactus1.TemplateCategory);
        Assert.Equal(2, Cactus1.Suggestions.Count);
        Assert.True(suggestions.SelectedSuggestion?.IsCurrent);
        Assert.Equal(2, suggestions.SelectedSuggestion?.Number);
        Assert.Equal("Replaced the prop with suggestion #2 (Plants / MEDIUMCACTUS).", _status.Message);
    }

    [AvaloniaFact]
    public async Task The_lists_can_show_the_templates_models_and_placements()
    {
        BuildBiomesViewModel tab = EditorWithPropSelected();
        await tab.Template.LoadAsync();

        tab.Template.ListTemplateModels = true;

        Assert.Equal([Cactus, Hive], tab.Editor.Models.Models.Select(model => model.Path));
        Assert.Equal("Models (from template)", tab.Editor.Models.Title);
        Assert.Equal(["FLORACLUMP", "GRASSCLUMP", "MYCLUMPX"], tab.Editor.Placements.Placements);
        Assert.Null(tab.Editor.Placements.SelectedPlacement); // barrenrockclump isn't in the template

        tab.Editor.Placements.SelectedPlacement = "MYCLUMPX";
        Assert.Contains("The game doesn't know this placement", tab.Editor.Placements.Info);

        tab.Template.ListTemplateModels = false;
        Assert.Equal(StandardLists.Placements, tab.Editor.Placements.Placements);
    }

    [AvaloniaFact]
    public async Task Without_templates_Refresh_says_where_to_put_them()
    {
        File.Delete(Path.Combine(_folders.BiomeTemplates, "test.csv"));
        var tab = new BuildBiomesViewModel(_project, _folders, _status, new FakeDialogs());

        Assert.Empty(tab.Template.Templates);
        Assert.False(tab.Template.RefreshSuggestionsCommand.CanExecute(null));
        Assert.Null(await tab.Template.LoadAsync());
        Assert.True(_status.IsError);
        Assert.Contains("Templates", _status.Message);
    }

    [AvaloniaFact]
    public void The_window_shows_the_lists()
    {
        var window = new MainWindow { DataContext = new MainWindowViewModel(_project, _folders, _status, new FakeDialogs()) };
        window.Show();
        BuildBiomesView view = Assert.IsType<BuildBiomesView>(window.Steps.SelectedContent);
        var tab = (BuildBiomesViewModel)view.DataContext!;
        PropListViewModel landmarks = tab.PropLists.Single(l => l.Category == PropCategory.Landmarks);
        landmarks.SelectedRow = landmarks.Rows[0];
        view.RightTabs.SelectedIndex = 1; // the 'models & suggested' tab: built when it's opened
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(StandardLists.ModelsFor(PropCategory.Landmarks).Distinct().Count(), view.ModelList.ItemCount);
        Assert.Equal(StandardLists.Placements.Count, view.PlacementList.ItemCount);
        Assert.Equal("BARRENROCKCLUMP", view.PlacementList.SelectedItem);
        Assert.Equal(1, view.TemplateChoice.ItemCount);
        Assert.True(view.UseModelButton.IsEffectivelyEnabled);
    }
}
