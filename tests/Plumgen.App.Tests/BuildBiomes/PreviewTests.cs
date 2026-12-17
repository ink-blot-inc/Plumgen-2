using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Plumgen.App.BuildBiomes;
using Plumgen.App.Shell;
using Plumgen.Core;
using Plumgen.Core.Biomes;
using Plumgen.Core.Preview;
using Plumgen.GameFiles;
using Plumgen.GameFiles.Tests;

namespace Plumgen.App.Tests.BuildBiomes;

/// <summary>
/// checks how preview ratings affect the biome list. separate game file tests cover the calculations.
/// </summary>
public class PreviewTests : IDisposable
{
    private const string Grass = "MODELS/PLANETS/BIOMES/COMMON/GRASS/NEWCROSSGRASS.SCENE.MBIN";
    private const string Tree = "MODELS/PLANETS/BIOMES/LUSH/HQTREES/HQTREE10.SCENE.MBIN";

    private readonly TemporaryFolder _appFolder = new();
    private readonly Project _project = new();
    private readonly StatusBarViewModel _status = new();
    private readonly FakeDialogs _dialogs = new();

    public PreviewTests()
    {
        var normal = new Biome("Biomes/Lush/Meadow");
        normal.Landmarks.Add(new Prop { ModelPath = Tree, Placement = "FOREST", Coverage = 0.3, FlatDensity = 0.02, MinScale = 1, MaxScale = 1.5, MinScaleY = 1, MaxScaleY = 1 });
        normal.DetailObjects.Add(new Prop { ModelPath = Grass, Placement = "GRASS", Coverage = 0.8, FlatDensity = 0.5, MinScale = 1, MaxScale = 1, MinScaleY = 1, MaxScaleY = 1 });
        _project.Biomes.Add(normal);
        Biome heavy = normal.Copy("Biomes/Lush/Jungle");
        heavy.DetailObjects[0] = heavy.DetailObjects[0] with { FlatDensity = 500 };
        _project.Biomes.Add(heavy);
    }

    public void Dispose()
    {
        _appFolder.Dispose();
        GC.SuppressFinalize(this);
    }

    private BuildBiomesViewModel NewTab() => new(_project, new AppFolders(_appFolder.Path), _status, _dialogs);

    [AvaloniaFact]
    public void The_selected_biome_is_previewed_with_its_rating_counts_and_comparison()
    {
        PreviewViewModel preview = NewTab().Preview;

        Assert.StartsWith("Biome: Biomes/Lush/Meadow  ·  ", preview.BiomeText);
        Assert.NotNull(preview.Map);
        Assert.NotEmpty(preview.Map.Dots);
        Assert.StartsWith("Landmarks: ", preview.Counts[1]);
        Assert.StartsWith("Performance (estimate): ", preview.PerformanceText);
        Assert.Equal(4, preview.Comparison.Count);
        Assert.StartsWith("Most like (vanilla): ", preview.ClosestText);
        Assert.Equal(2, preview.Heights.Count);
    }

    [AvaloniaFact]
    public void A_much_too_dense_biome_is_coloured_heavy_and_its_warnings_are_listed()
    {
        BuildBiomesViewModel tab = NewTab();

        Assert.True(tab.Biomes.Rows[1].IsHeavy);
        Assert.False(tab.Biomes.Rows[0].IsHeavy);

        tab.Biomes.SelectedRow = tab.Biomes.Rows[1];
        Assert.True(tab.Preview.HasHeavyProps);
        Assert.StartsWith("⚠ NEWCROSSGRASS: ", tab.Preview.WarningsText);
        Assert.StartsWith("Details: 1 warning, ", tab.Preview.DetailsText);

        tab.Preview.ColourBiomes = false;
        Assert.All(tab.Biomes.Rows, row => Assert.Null(row.Level));
    }

    [AvaloniaFact]
    public void Ignoring_detail_warnings_changes_the_colour_but_not_the_load()
    {
        BuildBiomesViewModel tab = NewTab();

        tab.Preview.IgnoreDetailWarnings = true;

        // the grass is still counted in the load: 500 per m² is far over 8x a typical biome
        Assert.Equal(RatingLevel.Heavy, tab.Biomes.Rows[1].Level);
        tab.Biomes.SelectedRow = tab.Biomes.Rows[1];
        Assert.Contains("(+1 detail, ignored)", tab.Preview.BiomeText);
    }

    [AvaloniaFact]
    public void Editing_a_prop_updates_the_preview_and_the_biomes_colour()
    {
        BuildBiomesViewModel tab = NewTab();
        PropListViewModel detail = tab.PropLists.Single(list => list.Category == PropCategory.DetailObjects);
        detail.SelectedRow = detail.Rows[0];
        tab.Editor.SelectedAttribute = tab.Editor.Attributes.Single(row => row.Name == "FlatDensity");

        tab.Editor.EditText = "500";
        tab.Editor.SaveCommand.Execute(null);

        Assert.True(tab.Biomes.Rows[0].IsHeavy);
        Assert.True(tab.Preview.HasHeavyProps);
        Assert.Equal(new PreviewHighlight(PropCategory.DetailObjects, 0), tab.Preview.Highlight);
    }

    [AvaloniaFact]
    public void Selecting_a_prop_highlights_it_and_a_side_view_click_selects_one()
    {
        BuildBiomesViewModel tab = NewTab();
        PropListViewModel landmarks = tab.PropLists.Single(list => list.Category == PropCategory.Landmarks);

        landmarks.SelectedRow = landmarks.Rows[0];
        Assert.Equal(new PreviewHighlight(PropCategory.Landmarks, 0), tab.Preview.Highlight);
        Assert.StartsWith("Selected: HQTREE10\n", tab.Preview.Note);

        PropHeight grass = tab.Preview.Heights.Single(h => h.Category == PropCategory.DetailObjects);
        tab.Preview.Hover(grass);
        Assert.StartsWith("NEWCROSSGRASS\n", tab.Preview.Note);
        tab.Preview.Pick(grass);
        Assert.Same(tab.PropLists.Single(list => list.Category == PropCategory.DetailObjects).Rows[0],
            tab.PropLists.Single(list => list.Category == PropCategory.DetailObjects).SelectedRow);
        Assert.Null(landmarks.SelectedRow);
    }

    [AvaloniaFact]
    public async Task Zoom_changes_the_maps_width_and_details_explain_the_map()
    {
        PreviewViewModel preview = NewTab().Preview;

        preview.ZoomOutCommand.Execute(null);
        Assert.Equal(240, preview.Extent);
        Assert.Equal(240, preview.Map?.Extent);
        Assert.Equal("240 m wide", preview.ExtentText);
        preview.Zoom(+1);
        preview.Zoom(+1);
        preview.Zoom(+1);
        Assert.False(preview.ZoomOutCommand.CanExecute(null));

        await preview.ShowDetailsCommand.ExecuteAsync(null);
        Assert.Contains("HOW THIS MAP IS MADE", Assert.Single(_dialogs.Asked).Message);
    }

    [AvaloniaFact]
    public void In_the_window_the_map_side_view_and_bars_get_their_data()
    {
        var window = new MainWindow { DataContext = new MainWindowViewModel(_project, new AppFolders(_appFolder.Path), _status, _dialogs) };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        BuildBiomesView view = Assert.IsType<BuildBiomesView>(window.Steps.SelectedContent);

        Assert.Equal("Preview", (view.RightTabs.SelectedItem as Avalonia.Controls.TabItem)?.Header);
        Assert.NotNull(view.MainMap.Map);
        Assert.NotNull(view.SideView.Heights);
        Assert.True(view.MainMap.Bounds.Width > 50);
        Assert.Equal(view.MainMap.Bounds.Width, view.MainMap.Bounds.Height); // square
    }
}
