using Avalonia.Headless.XUnit;
using Plumgen.App.BuildBiomes;
using Plumgen.App.Dialogs;
using Plumgen.App.Shell;
using Plumgen.Core;
using Plumgen.Core.Biomes;
using Plumgen.GameFiles;
using Plumgen.GameFiles.Tests;

namespace Plumgen.App.Tests.BuildBiomes;

/// <summary>'apply to many props...'.</summary>
public class BulkEditTests : IDisposable
{
    private const string Rock = "MODELS/PLANETS/BIOMES/BARREN/ROCKS/LARGEROCK.SCENE.MBIN";

    private readonly TemporaryFolder _appFolder = new();
    private readonly Project _project = new();
    private readonly StatusBarViewModel _status = new();
    private readonly FakeDialogs _dialogs = new();

    public BulkEditTests()
    {
        foreach (string name in new[] { "Biomes/Barren/Barren 1", "Biomes/Barren/Barren 2" })
        {
            var biome = new Biome(name);
            biome.Landmarks.Add(new Prop { ModelPath = Rock, Placement = "ROCKCLUMP", MaxScale = 1.5 });
            biome.Landmarks.Add(new Prop { ModelPath = Rock, Placement = "ROCKCLUMP", MaxScale = 2 });
            biome.Objects.Add(new Prop { ModelPath = Rock, Placement = "ROCKCLUMP", MaxScale = 1 });
            _project.Biomes.Add(biome);
        }
    }

    public void Dispose()
    {
        _appFolder.Dispose();
        GC.SuppressFinalize(this);
    }

    // select maximum scale on the first landmark and enter the test value.
    private BuildBiomesViewModel TabWith(string attribute, string typed)
    {
        var tab = new BuildBiomesViewModel(_project, new AppFolders(_appFolder.Path), _status, _dialogs);
        PropListViewModel landmarks = tab.PropLists.Single(list => list.Category == PropCategory.Landmarks);
        landmarks.SelectedRow = landmarks.Rows[0];
        tab.Editor.SelectedAttribute = tab.Editor.Attributes.Single(row => row.Name == attribute);
        tab.Editor.EditText = typed;
        return tab;
    }

    [AvaloniaFact]
    public async Task Doubles_every_value_in_the_chosen_lists_of_all_biomes_and_can_be_undone()
    {
        BuildBiomesViewModel tab = TabWith("MaxScale", "1*2");
        _dialogs.AnswerBulkEdit(new BulkEditChoice(AllBiomes: true, [PropCategory.Landmarks]));

        await tab.Bulk.ApplyCommand.ExecuteAsync(null);

        BulkEditQuestion question = Assert.Single(_dialogs.BulkEditsAsked);
        Assert.Equal(("MaxScale", "multiplied by 2", PropCategory.Landmarks, 2),
            (question.AttributeName, question.Change, question.SelectedCategory, question.BiomeCount));
        Assert.All(_project.Biomes, biome => Assert.Equal([3.0, 4.0], biome.Landmarks.Select(prop => prop.MaxScale)));
        Assert.All(_project.Biomes, biome => Assert.Equal(1, biome.Objects[0].MaxScale));
        Assert.Equal("3", tab.Editor.EditText); // the selected prop shows its new value
        Assert.Equal("Bulk edit done: MaxScale multiplied by 2 for Landmarks in all 2 biomes (4 props changed).", _status.Message);

        tab.UndoCommand.Execute(null);
        Assert.All(_project.Biomes, biome => Assert.Equal([1.5, 2.0], biome.Landmarks.Select(prop => prop.MaxScale)));
        Assert.Equal("Undid: Bulk edit MaxScale.", _status.Message);
    }

    [AvaloniaFact]
    public async Task Only_the_selected_biome_changes_when_asked()
    {
        BuildBiomesViewModel tab = TabWith("MaxScale", "0.5");
        _dialogs.AnswerBulkEdit(new BulkEditChoice(AllBiomes: false, [PropCategory.Landmarks, PropCategory.Objects]));

        await tab.Bulk.ApplyCommand.ExecuteAsync(null);

        Assert.Equal([0.5, 0.5], _project.Biomes[0].Landmarks.Select(prop => prop.MaxScale));
        Assert.Equal(0.5, _project.Biomes[0].Objects[0].MaxScale);
        Assert.Equal([1.5, 2.0], _project.Biomes[1].Landmarks.Select(prop => prop.MaxScale));
    }

    [AvaloniaFact]
    public async Task Placement_comes_from_the_Placement_list()
    {
        BuildBiomesViewModel tab = TabWith("Placement", "");
        tab.Editor.Placements.SelectedPlacement = "FOREST";
        _dialogs.AnswerBulkEdit(new BulkEditChoice(AllBiomes: true, [PropCategory.Objects]));

        await tab.Bulk.ApplyCommand.ExecuteAsync(null);

        Assert.All(_project.Biomes, biome => Assert.Equal("FOREST", biome.Objects[0].Placement));
        Assert.All(_project.Biomes, biome => Assert.Equal("ROCKCLUMP", biome.Landmarks[0].Placement));
    }

    [AvaloniaTheory]
    [InlineData("MaxAngle", "1*1.5", "only be multiplied by a whole number")]
    [InlineData("MaxScale", "huge", "must be a number")]
    public async Task A_value_that_cant_be_used_is_refused_without_asking(string attribute, string typed, string reason)
    {
        BuildBiomesViewModel tab = TabWith(attribute, typed);

        await tab.Bulk.ApplyCommand.ExecuteAsync(null);

        Assert.Empty(_dialogs.BulkEditsAsked);
        Assert.True(_status.IsError);
        Assert.Contains(reason, _status.Message);
    }

    [AvaloniaFact]
    public async Task Cancelling_changes_nothing()
    {
        BuildBiomesViewModel tab = TabWith("MaxScale", "9");

        await tab.Bulk.ApplyCommand.ExecuteAsync(null); // no prepared answer: cancelled

        Assert.Equal(1.5, _project.Biomes[0].Landmarks[0].MaxScale);
        Assert.Equal("Bulk edit cancelled.", _status.Message);
        Assert.False(tab.UndoCommand.CanExecute(null));
    }
}
