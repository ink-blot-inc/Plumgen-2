using Plumgen.Core.Biomes;
using Plumgen.Core.Editing;
using Plumgen.Core.Planets;

namespace Plumgen.Core.Tests.Editing;

public class UndoHistoryTests
{
    private readonly Project _project = new();
    private readonly UndoHistory<string> _history = new();

    public UndoHistoryTests()
    {
        foreach (string name in new[] { "A", "B", "C" })
        {
            var biome = new Biome(name);
            biome.Landmarks.Add(new Prop { ModelPath = $"{name}.SCENE.MBIN", Placement = "ROCKCLUMP", MaxScale = 1 });
            _project.Biomes.Add(biome);
        }
    }

    private Biome A => _project.Biomes.Single(biome => biome.Name is "A" or "A2");

    [Fact]
    public void Undo_puts_a_changed_prop_back_and_redo_changes_it_again()
    {
        ProjectSnapshot before = ProjectSnapshot.Take(_project, [A]);
        A.Landmarks[0] = A.Landmarks[0] with { MaxScale = 3 };
        _history.Push("Edit MaxScale", before, "selected before");

        UndoStep<string>? undone = _history.Undo();
        Assert.Equal(1, A.Landmarks[0].MaxScale);
        Assert.Equal("Edit MaxScale", undone?.Description);
        Assert.Equal("selected before", undone?.Selection);
        Assert.Equal("Edit MaxScale", _history.NextRedo);

        UndoStep<string>? redone = _history.Redo();
        Assert.Equal(3, A.Landmarks[0].MaxScale);
        Assert.Equal("selected before", redone?.Selection); // both show where the change was made
        Assert.Equal("Edit MaxScale", _history.NextUndo);
    }

    [Fact]
    public void Undo_brings_back_a_deleted_biome_in_its_place_and_an_old_name()
    {
        Biome b = _project.Biomes[1];
        ProjectSnapshot before = ProjectSnapshot.Take(_project, []);
        _project.Biomes.Remove(b);
        _history.Push("Delete biome", before, "");
        ProjectSnapshot beforeRename = ProjectSnapshot.Take(_project, [A]);
        A.Name = "A2";
        _history.Push("Rename biome", beforeRename, "");

        _history.Undo();
        _history.Undo();

        Assert.Equal(["A", "B", "C"], _project.Biomes.Select(biome => biome.Name));
        Assert.Same(b, _project.Biomes[1]);
        Assert.False(_history.CanUndo);
        Assert.Equal("Delete biome", _history.NextRedo);
    }

    [Fact]
    public void Planet_settings_are_saved_when_asked_and_restored_as_a_copy()
    {
        var row = new TileTypeRow("Grass", 1);
        row.ObjectFiles.Add("OLD.MBIN");
        _project.Spawner.UniversalTileTypes.Add(row);
        ProjectSnapshot before = ProjectSnapshot.Take(_project, [A], withSpawner: true);
        row.ObjectFiles[0] = "NEW.MBIN";
        _history.Push("Rename biome", before, "");

        _history.Undo();
        Assert.Equal("OLD.MBIN", _project.Spawner.UniversalTileTypes[0].ObjectFiles[0]);

        _history.Redo();
        Assert.Equal("NEW.MBIN", _project.Spawner.UniversalTileTypes[0].ObjectFiles[0]);
        _history.Undo();
        Assert.Equal("OLD.MBIN", _project.Spawner.UniversalTileTypes[0].ObjectFiles[0]); // restored twice: still right
    }

    [Fact]
    public void A_new_change_clears_redo_and_only_the_last_50_steps_are_kept()
    {
        int changes = 0;
        _history.Changed += () => changes++;
        for (int i = 0; i < UndoHistory<string>.MaxSteps + 5; i++)
        {
            _history.Push($"Step {i}", ProjectSnapshot.Take(_project, [A]), "");
        }
        _history.Undo();
        Assert.True(_history.CanRedo);

        _history.Push("New step", ProjectSnapshot.Take(_project, [A]), "");

        Assert.False(_history.CanRedo);
        int steps = 0;
        while (_history.Undo() is not null)
        {
            steps++;
        }
        Assert.Equal(UndoHistory<string>.MaxSteps, steps);
        Assert.True(changes > 0);
        Assert.Null(_history.Undo());
    }
}
