using Avalonia.Headless.XUnit;
using Plumgen.App.BuildBiomes;
using Plumgen.App.Shell;
using Plumgen.Core;
using Plumgen.Core.Biomes;
using Plumgen.GameFiles;
using Plumgen.GameFiles.Presets;
using Plumgen.GameFiles.Tests;

namespace Plumgen.App.Tests.BuildBiomes;

/// <summary>'save as preset' and 'load preset...'.</summary>
public class PresetTests : IDisposable
{
    private readonly TemporaryFolder _appFolder = new();
    private readonly AppFolders _folders;
    private readonly Project _project = new();
    private readonly StatusBarViewModel _status = new();
    private readonly FakeDialogs _dialogs = new();

    public PresetTests()
    {
        _folders = new AppFolders(_appFolder.Path);
        _folders.CreateMissingFolders();
        var biome = new Biome("Biomes/Barren/Dusty Plains");
        biome.Landmarks.Add(new Prop { ModelPath = "MODELS/PLANETS/BIOMES/BARREN/ROCKS/LARGEROCK.SCENE.MBIN", Placement = "ROCKCLUMP", MaxScale = 2.5 });
        _project.Biomes.Add(biome);
    }

    public void Dispose()
    {
        _appFolder.Dispose();
        GC.SuppressFinalize(this);
    }

    private BuildBiomesViewModel NewTab() => new(_project, _folders, _status, _dialogs);

    private string PresetPath(string name) => Path.Combine(_folders.Presets, name);

    [AvaloniaFact]
    public async Task Save_asks_then_writes_the_selected_biome_named_after_the_last_part_of_its_name()
    {
        _dialogs.Answer(0); // yes

        await NewTab().Presets.SaveCommand.ExecuteAsync(null);

        Assert.Contains("as 'Dusty Plains.json'", Assert.Single(_dialogs.Asked).Message);
        Biome saved = BiomePresetFile.Load(PresetPath("Dusty Plains.json"));
        Assert.True(saved.HasSameContentAs(_project.Biomes[0]));
        Assert.Equal("Saved preset 'Presets/Dusty Plains.json'.", _status.Message);
    }

    [AvaloniaFact]
    public async Task Answering_No_saves_nothing()
    {
        _dialogs.Answer(1);

        await NewTab().Presets.SaveCommand.ExecuteAsync(null);

        Assert.False(File.Exists(PresetPath("Dusty Plains.json")));
    }

    [AvaloniaFact]
    public async Task Load_adds_the_picked_presets_at_the_end_and_renames_one_whose_name_is_taken()
    {
        var other = new Biome("Biomes/Lush/Meadow");
        BiomePresetFile.Save(other, PresetPath("Meadow.json"));
        BiomePresetFile.Save(_project.Biomes[0], PresetPath("Dusty Plains.json"));
        BuildBiomesViewModel tab = NewTab();
        _dialogs.Pick("Dusty Plains.json", "Meadow.json");

        await tab.Presets.LoadCommand.ExecuteAsync(null);

        Assert.Equal(["Dusty Plains.json", "Meadow.json"], Assert.Single(_dialogs.PicksAsked).Items);
        Assert.Equal(["Biomes/Barren/Dusty Plains", "Biomes/Barren/Dusty Plains_Copy", "Biomes/Lush/Meadow"], _project.Biomes.Select(b => b.Name));
        Assert.Equal(2.5, _project.Biomes[1].Landmarks[0].MaxScale);
        Assert.Equal("Biomes/Lush/Meadow", tab.Biomes.SelectedBiome?.Name);
        Assert.Equal("Loaded 2 presets. To avoid duplicate names, PLUMGEN loaded 'Biomes/Barren/Dusty Plains' as 'Biomes/Barren/Dusty Plains_Copy'.", _status.Message);

        tab.UndoCommand.Execute(null); // one step for both
        Assert.Single(_project.Biomes);
    }

    [AvaloniaFact]
    public async Task A_broken_preset_is_reported_and_the_others_still_load()
    {
        File.WriteAllText(PresetPath("Broken.json"), "{ not json");
        BiomePresetFile.Save(new Biome("Biomes/Lush/Meadow"), PresetPath("Meadow.json"));
        _dialogs.Pick("Broken.json", "Meadow.json");

        await NewTab().Presets.LoadCommand.ExecuteAsync(null);

        Assert.Equal(2, _project.Biomes.Count);
        Assert.True(_status.IsError);
        Assert.Contains("couldn't read 1 more", _status.Message);
    }

    [AvaloniaFact]
    public async Task Without_presets_it_says_how_to_make_one()
    {
        await NewTab().Presets.LoadCommand.ExecuteAsync(null);

        Assert.Empty(_dialogs.PicksAsked);
        Assert.Contains("There are no presets", _status.Message);
    }
}
