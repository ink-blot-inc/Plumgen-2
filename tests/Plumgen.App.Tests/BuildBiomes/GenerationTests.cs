using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Plumgen.App.BuildBiomes;
using Plumgen.App.Dialogs;
using Plumgen.App.Shell;
using Plumgen.Core;
using Plumgen.Core.Biomes;
using Plumgen.Core.Common;
using Plumgen.Core.Generation;
using Plumgen.GameFiles;
using Plumgen.GameFiles.Settings;
using Plumgen.GameFiles.Tests;

namespace Plumgen.App.Tests.BuildBiomes;

/// <summary>'+ new biome', 'generate several', 'configure generated biomes' and '+ add' in the biome editor.</summary>
public class GenerationTests : IDisposable
{
    private const string Cactus = "MODELS/PLANETS/BIOMES/BARREN/PLANTS/MEDIUMCACTUS.SCENE.MBIN";
    private const string Hive = "MODELS/PLANETS/BIOMES/BARREN/HQ/LARGEHIVE.SCENE.MBIN";

    // a tiny biome template: a cactus and a hive (landmarks), a cactus (objects)
    private const string TemplateCsv =
        "Type,Filename,Placement,MinHeight,MaxHeight,MinAngle,MaxAngle,MinScale,MaxScale,MinScaleY,MaxScaleY,PatchEdgeScaling,MaxXZRotation,MaxYRotation,MaxRaise,MaxLower,DestroyedByPlayerShip,DestroyedByTerrainEdit,IsFloatingIsland,CreaturesCanEat,Coverage,FlatDensity,SlopeDensity,SlopeMultiplier,DrawDistance\n" +
        $"Instanced,{Cactus},FLORACLUMP,-1,128,0,40,0.7,0.9,1,1,0,6,180,0,0,TRUE,TRUE,FALSE,FALSE,0.2,0.05,0.05,1,Landmarks\n" +
        $"Instanced,{Cactus},GRASSCLUMP,-1,128,0,35,0.4,1.8,1,1,0,4,180,0,0,TRUE,TRUE,FALSE,FALSE,0.23,0.03,0.03,1,Objects\n" +
        $"Instanced,{Hive},MYCLUMPX,-1,128,0,20,1,2,1,1,0,0,180,0,0,TRUE,TRUE,FALSE,FALSE,0.1,0.01,0.01,1,Landmarks\n";

    private readonly TemporaryFolder _appFolder = new();
    private readonly AppFolders _folders;
    private readonly Project _project = new();
    private readonly StatusBarViewModel _status = new();
    private readonly FakeDialogs _dialogs = new();
    private readonly string _settingsFile;

    public GenerationTests()
    {
        _folders = new AppFolders(_appFolder.Path);
        _folders.CreateMissingFolders();
        File.WriteAllText(Path.Combine(_folders.BiomeTemplates, "test.csv"), TemplateCsv);
        _settingsFile = Path.Combine(_appFolder.Path, "user_settings.json");
    }

    public void Dispose()
    {
        _appFolder.Dispose();
        GC.SuppressFinalize(this);
    }

    // the tab with 'generate from it' ticked for the test template (it's not a built-in one: that asks first)
    private BuildBiomesViewModel NewTab(long seed = 7)
    {
        var tab = new BuildBiomesViewModel(_project, _folders, _status, _dialogs, new SettingsStore(new UserSettings(), _settingsFile),
            new PythonRandom(seed));
        _dialogs.Answer(0); // confirm generation from the custom template.
        tab.Template.GenerateFromTemplate = true;
        return tab;
    }

    // in the settings window: every slot always used (so a new biome surely gets props)
    private static bool EverySlotUsed(GenerationConfigViewModel editor)
    {
        foreach (SlotRow row in editor.Lists.SelectMany(list => list.Rows))
        {
            row.Chance = 100;
        }
        return true;
    }

    private static PropListViewModel Landmarks(BuildBiomesViewModel tab) => tab.PropLists.Single(list => list.Category == PropCategory.Landmarks);

    [AvaloniaFact]
    public void Density_summary_and_custom_controls_share_settings_and_keep_save_visible()
    {
        var editor = new GenerationConfigViewModel(new GenerationConfig(), "Save & Create Biome");
        var window = new GenerationConfigWindow { DataContext = editor };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        Assert.DoesNotContain(window.GetVisualDescendants().OfType<TabControl>(), tab => tab.IsEffectivelyVisible);
        Assert.InRange(window.ClientSize.Height, 1, 630);

        window.Customize.IsChecked = true;
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        var tabs = Assert.Single(window.GetVisualDescendants().OfType<TabControl>());
        Assert.True(tabs.IsEffectivelyVisible);
        Assert.Equal(4, tabs.ItemCount);
        editor.Lists[0].Rows[0].Chance = 75;
        window.Customize.IsChecked = false;
        Dispatcher.UIThread.RunJobs();
        Assert.True(window.SaveCustomButton.IsEffectivelyVisible);
        Assert.Equal(75, editor.Lists[0].Rows[0].Chance);
        Assert.DoesNotContain(window.SaveButton.GetVisualAncestors(), parent => parent is ScrollViewer);
        window.Close();
    }

    [AvaloniaFact]
    public void A_custom_template_asks_before_generating_from_it_and_No_unticks_it()
    {
        var tab = new BuildBiomesViewModel(_project, _folders, _status, _dialogs);
        _dialogs.Answer(1); // no

        tab.Template.GenerateFromTemplate = true;

        Assert.Equal("Custom Biome Template (CSV)", _dialogs.Asked.Single().Title);
        Assert.False(tab.Template.GenerateFromTemplate);
        Assert.Equal("+ New Biome", tab.Generation.NewBiomeText);
    }

    [AvaloniaFact]
    public async Task The_first_New_Biome_shows_the_settings_saves_them_and_creates_a_selected_biome()
    {
        BuildBiomesViewModel tab = NewTab();
        _dialogs.EditGenerationConfig(editor =>
        {
            editor.ShowAtStart = false;
            return EverySlotUsed(editor);
        });

        await tab.Generation.NewBiomeCommand.ExecuteAsync(null);

        Assert.Equal("Save & Create Biome", _dialogs.ConfigEditsShown.Single().SaveText);
        Biome biome = Assert.Single(_project.Biomes);
        // seed 7 yields the session suffix k20.
        Assert.Equal("Biomes/Plumgen2_K20/Biome 1", biome.Name);
        Assert.NotEmpty(biome.Landmarks);
        Assert.All(biome.Landmarks.Concat(biome.Objects), prop => Assert.Contains(prop.ModelPath, new[] { Cactus, Hive }));
        Assert.Same(biome, tab.Biomes.SelectedBiome);
        Assert.Equal($"Created '{biome.Name}'. Click a prop in panel II to edit it.", _status.Message);

        // the settings are in the settings file
        GenerationConfig saved = GenerationConfigSetting.Read(UserSettings.Load(_settingsFile));
        Assert.False(saved.ShowAtStart);
        Assert.Equal("custom", saved.Preset);

        // the next one doesn't ask again, and gets the next number
        await tab.Generation.NewBiomeCommand.ExecuteAsync(null);
        Assert.Single(_dialogs.ConfigEditsShown);
        Assert.EndsWith("/Biome 2", _project.Biomes[1].Name);
    }

    [AvaloniaFact]
    public async Task Cancelling_the_first_settings_window_creates_nothing()
    {
        BuildBiomesViewModel tab = NewTab();

        await tab.Generation.NewBiomeCommand.ExecuteAsync(null); // no answer prepared: cancelled

        Assert.Empty(_project.Biomes);
        Assert.False(tab.UndoCommand.CanExecute(null));
    }

    [AvaloniaFact]
    public async Task The_same_seed_gives_the_same_biome()
    {
        async Task<Biome> Generate()
        {
            _project.Biomes.Clear();
            BuildBiomesViewModel tab = NewTab(seed: 123);
            _dialogs.EditGenerationConfig(EverySlotUsed);
            await tab.Generation.NewBiomeCommand.ExecuteAsync(null);
            return _project.Biomes.Single();
        }

        Biome first = await Generate();
        Biome second = await Generate();

        Assert.Equal("Biomes/Plumgen2_B35/Biome 1", first.Name); // seed 123 yields the session suffix b35.
        Assert.Equal(first.Name, second.Name);
        Assert.Equal(first.Landmarks, second.Landmarks);
        Assert.Equal(first.Objects, second.Objects);
    }

    [AvaloniaFact]
    public async Task Generate_Several_makes_that_many_biomes_in_one_undo_step()
    {
        BuildBiomesViewModel tab = NewTab();
        _dialogs.AnswerSeveralBiomes(new SeveralBiomes(3, BlendMode: true)).EditGenerationConfig(EverySlotUsed);

        await tab.Generation.GenerateSeveralCommand.ExecuteAsync(null);

        Assert.Equal("Save & Create 3 Biomes", _dialogs.ConfigEditsShown.Single().SaveText);
        Assert.Equal(3, _project.Biomes.Count);
        Assert.Equal("Created 3 new biomes.", _status.Message);
        Assert.Same(_project.Biomes[2], tab.Biomes.SelectedBiome);

        tab.UndoCommand.Execute(null);
        Assert.Empty(_project.Biomes);
        Assert.Equal("Undid: New 3 biomes.", _status.Message);
    }

    [AvaloniaFact]
    public async Task Configure_saves_the_settings_and_new_biomes_use_them_without_asking()
    {
        BuildBiomesViewModel tab = NewTab();
        _dialogs.EditGenerationConfig(editor =>
        {
            editor.Densities.Single(choice => choice.Name == "low").IsChecked = true;
            return true;
        });

        await tab.Generation.ConfigureCommand.ExecuteAsync(null);
        await tab.Generation.NewBiomeCommand.ExecuteAsync(null);

        Assert.Equal("Save", _dialogs.ConfigEditsShown.Single().SaveText); // only the configure window
        Assert.Equal("low", tab.Generation.Config.Preset);
        Assert.Equal("low", GenerationConfigSetting.Read(UserSettings.Load(_settingsFile)).Preset);
        Assert.Single(_project.Biomes);
    }

    [AvaloniaFact]
    public async Task Add_puts_a_new_prop_in_the_selected_biome_selects_it_and_undo_removes_it()
    {
        _project.Biomes.Add(new Biome("Biomes/Barren/Empty"));
        BuildBiomesViewModel tab = NewTab();

        await Landmarks(tab).AddCommand.ExecuteAsync(null);

        Prop added = Assert.Single(_project.Biomes[0].Landmarks);
        Assert.Contains(added.ModelPath, new[] { Cactus, Hive });
        Assert.NotEqual("WORDSTONE", added.Placement); // the template's settings
        Assert.Same(Landmarks(tab).Rows[0], Landmarks(tab).SelectedRow);
        Assert.Equal("Added a new Landmark to 'Biomes/Barren/Empty'.", _status.Message);
        Assert.Equal("1 prop", tab.Biomes.SelectedRow?.PropCountText);

        tab.UndoCommand.Execute(null);
        Assert.Empty(_project.Biomes[0].Landmarks);
        Assert.Equal("Undid: Add Landmark.", _status.Message);
    }

    [AvaloniaFact]
    public async Task Add_to_every_biome_asks_first()
    {
        _project.Biomes.Add(new Biome("Biomes/Barren/A"));
        _project.Biomes.Add(new Biome("Biomes/Barren/B"));
        BuildBiomesViewModel tab = NewTab();

        _dialogs.Answer(1); // no
        await Landmarks(tab).AddToAllCommand.ExecuteAsync(null);
        Assert.All(_project.Biomes, biome => Assert.Empty(biome.Landmarks));
        Assert.Equal("Add to Every Biome?", _dialogs.Asked[^1].Title);

        _dialogs.Answer(0); // yes
        await Landmarks(tab).AddToAllCommand.ExecuteAsync(null);
        Assert.All(_project.Biomes, biome => Assert.Single(biome.Landmarks));
        Assert.Equal("Added a new Landmark to 2 of 2 biomes.", _status.Message);

        tab.UndoCommand.Execute(null);
        Assert.All(_project.Biomes, biome => Assert.Empty(biome.Landmarks));
    }

    [AvaloniaFact]
    public async Task Add_without_a_selected_biome_says_what_to_do()
    {
        BuildBiomesViewModel tab = NewTab();

        await Landmarks(tab).AddCommand.ExecuteAsync(null);

        Assert.StartsWith("Select a biome first", _status.Message);
    }
}
