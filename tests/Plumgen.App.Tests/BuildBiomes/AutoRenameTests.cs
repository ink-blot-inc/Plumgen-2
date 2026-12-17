using Avalonia.Headless.XUnit;
using Plumgen.App.BuildBiomes;
using Plumgen.App.Shell;
using Plumgen.Core;
using Plumgen.Core.Biomes;
using Plumgen.Core.Planets;
using Plumgen.GameFiles;
using Plumgen.GameFiles.Tests;

namespace Plumgen.App.Tests.BuildBiomes;

/// <summary>covers automatic naming and resetting names. separate fixture tests check tag selection.</summary>
public class AutoRenameTests : IDisposable
{
    private const string FrozenTree = "MODELS/PLANETS/BIOMES/FROZEN/LARGEPROPS/LARGETREE.SCENE.MBIN";
    private const string LushTree = "MODELS/PLANETS/BIOMES/LUSH/HQTREES/HQTREE.SCENE.MBIN";

    private readonly TemporaryFolder _appFolder = new();
    private readonly Project _project = new();
    private readonly StatusBarViewModel _status = new();

    public AutoRenameTests()
    {
        _project.Biomes.Add(NewBiome("Biomes/Mine/Biome 1", FrozenTree));
        _project.Biomes.Add(NewBiome("Biomes/Mine/Biome 2_Barren", LushTree));
    }

    public void Dispose()
    {
        _appFolder.Dispose();
        GC.SuppressFinalize(this);
    }

    private static Biome NewBiome(string name, string model)
    {
        var biome = new Biome(name);
        biome.Landmarks.Add(new Prop { ModelPath = model, Placement = "FOREST" });
        return biome;
    }

    private BuildBiomesViewModel NewTab() => new(_project, new AppFolders(_appFolder.Path), _status, new FakeDialogs());

    [AvaloniaFact]
    public void Auto_Rename_adds_each_biomes_top_tags_as_one_undo_step()
    {
        BuildBiomesViewModel tab = NewTab();

        tab.Biomes.AutoRenameCommand.Execute(null);

        Assert.Equal(["Biomes/Mine/Biome 1_Frozen", "Biomes/Mine/Biome 2_Lush"], _project.Biomes.Select(b => b.Name));
        Assert.Equal(["Biomes/Mine/Biome 1_Frozen", "Biomes/Mine/Biome 2_Lush"], tab.Biomes.Rows.Select(row => row.Name));
        Assert.Equal("Biomes/Mine/Biome 1_Frozen", tab.Biomes.RenameText);
        Assert.StartsWith("Renamed 2 biomes using prop tags", _status.Message);

        tab.UndoCommand.Execute(null);
        Assert.Equal(["Biomes/Mine/Biome 1", "Biomes/Mine/Biome 2_Barren"], _project.Biomes.Select(b => b.Name));
    }

    [AvaloniaFact]
    public void Auto_Rename_also_renames_the_biomes_already_placed_in_step_2()
    {
        // biome 1 on a sub-biome tile type and on a universal one; biome 2 nowhere
        var row = new Plumgen.Core.Planets.TileTypeRow("Base", 1);
        row.ObjectFiles.Add(SpawnerReferences.PathOf("Biomes/Mine/Biome 1"));
        row.ObjectFiles.Add("METADATA/SIMULATION/SOLARSYSTEM/BIOMES/LUSH/LUSHOBJECTSFULL.MBIN"); // a vanilla file: untouched
        var subBiome = new Plumgen.Core.Planets.SubBiome("METADATA/SIMULATION/SOLARSYSTEM/BIOMES/LUSH/LUSHBIOME.MXML");
        subBiome.TileTypes.Add(row);
        _project.Spawner.SubBiomes.Add(subBiome);
        var cave = new Plumgen.Core.Planets.TileTypeRow("Cave", 1);
        cave.ObjectFiles.Add(SpawnerReferences.PathOf("Biomes/Mine/Biome 1"));
        _project.Spawner.UniversalTileTypes.Add(cave);
        BuildBiomesViewModel tab = NewTab();

        tab.Biomes.AutoRenameCommand.Execute(null);

        Assert.Equal([SpawnerReferences.PathOf("Biomes/Mine/Biome 1_Frozen"), "METADATA/SIMULATION/SOLARSYSTEM/BIOMES/LUSH/LUSHOBJECTSFULL.MBIN"], row.ObjectFiles);
        Assert.Equal([SpawnerReferences.PathOf("Biomes/Mine/Biome 1_Frozen")], cave.ObjectFiles);
        Assert.Contains("Updated 2 Spawner references", _status.Message, StringComparison.Ordinal);

        tab.UndoCommand.Execute(null); // one step undoes both
        Assert.Equal(SpawnerReferences.PathOf("Biomes/Mine/Biome 1"), _project.Spawner.UniversalTileTypes[0].ObjectFiles[0]);
    }

    [AvaloniaFact]
    public void Reset_cuts_names_at_the_first_underscore()
    {
        BuildBiomesViewModel tab = NewTab();

        tab.Biomes.ResetRenamesCommand.Execute(null);

        Assert.Equal(["Biomes/Mine/Biome 1", "Biomes/Mine/Biome 2"], _project.Biomes.Select(b => b.Name));
    }

    [AvaloniaFact]
    public void A_biome_keeps_its_name_when_the_new_one_is_another_biomes()
    {
        _project.Biomes.Add(NewBiome("Biomes/Mine/Biome 1_Toxic", FrozenTree)); // would also become "biome 1_frozen"
        BuildBiomesViewModel tab = NewTab();

        tab.Biomes.AutoRenameCommand.Execute(null);

        Assert.Equal(["Biomes/Mine/Biome 1_Frozen", "Biomes/Mine/Biome 2_Lush", "Biomes/Mine/Biome 1_Toxic"], _project.Biomes.Select(b => b.Name));
        Assert.EndsWith("Skipped 1 duplicate name.", _status.Message);
    }
}
