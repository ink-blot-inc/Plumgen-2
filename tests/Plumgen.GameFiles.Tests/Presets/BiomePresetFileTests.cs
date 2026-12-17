using System.Text.Json;
using Plumgen.Core.Biomes;
using Plumgen.GameFiles.Presets;

namespace Plumgen.GameFiles.Tests.Presets;

/// <summary>checks compatibility with json presets saved by plumgen 1.</summary>
public class BiomePresetFileTests
{
    private static readonly string OldFormatPreset = TestData.PathOf("Presets", "old-format.json");
    private static readonly string SavedByPython = TestData.PathOf("Presets", "saved-by-python.json");

    [Fact]
    public void Old_presets_get_the_attributes_added_since_with_the_Python_apps_values()
    {
        Biome biome = BiomePresetFile.Load(OldFormatPreset);

        Prop cactus = Assert.Single(biome.Landmarks);
        Assert.Equal("MODELS/PLANETS/BIOMES/BARREN/PLANTS/MEDIUMCACTUS.SCENE.MBIN", cactus.ModelPath);
        Assert.Equal("BARRENROCKCLUMP", cactus.Placement);
        Assert.Equal(PropType.Instanced, cactus.Type);
        Assert.Equal(180, cactus.MaxYRotation);
        Assert.Equal(0, cactus.MaxRaise);
        Assert.False(cactus.IsFloatingIsland);
        // values after the inserted ones are still in the right place
        Assert.Equal(0.4, cactus.MinScale);
        Assert.Equal(0.086, cactus.FlatDensity);
        Assert.Equal(PropCategory.Landmarks, cactus.TemplateCategory);
    }

    [Fact]
    public void Suggestions_are_read_and_upgraded_too()
    {
        Biome biome = BiomePresetFile.Load(OldFormatPreset);

        Prop cactus = biome.Landmarks[0];
        Assert.Equal(2, cactus.Suggestions.Count);
        Assert.All(cactus.Suggestions, s => Assert.Equal(180, s.MaxYRotation));
        Assert.All(cactus.Suggestions, s => Assert.Empty(s.Suggestions));
        // the second suggestion has an empty ship damage flag, which defaults to true.
        Assert.True(cactus.Suggestions[1].DestroyedByPlayerShip);
    }

    [Fact]
    public void Saving_writes_exactly_what_the_Python_app_writes()
    {
        using var folder = new TemporaryFolder();
        string path = folder.File("preset.json");

        BiomePresetFile.Save(BiomePresetFile.Load(OldFormatPreset), path);

        SameText.AssertFilesEqual(SavedByPython, path);
    }

    [Theory]
    [InlineData("Biomes/../../../../Users/x/evil", "Biomes/Users/x/evil")]
    [InlineData("..\\..\\evil", "evil")]
    [InlineData("C:\\Windows\\x", "C/Windows/x")]
    [InlineData("/etc/x", "etc/x")]
    [InlineData("..", "Biomes/Preset")]
    [InlineData("Biomes/My Mod/Biome 1", "Biomes/My Mod/Biome 1")] // normal names stay as they are
    [InlineData("Biomes/Mod.v2/Lush (old)", "Biomes/Mod.v2/Lush (old)")]
    public void A_shared_preset_cant_name_its_biome_so_that_the_export_writes_outside_the_mod(string name, string loaded)
    {
        // presets are shared online: the biome's name decides where its file goes in the exported mod
        using var folder = new TemporaryFolder();
        string path = folder.File("preset.json");
        string json = File.ReadAllText(SavedByPython);
        File.WriteAllText(path, System.Text.RegularExpressions.Regex.Replace(json, "\"filename\": \"[^\"]*\"",
            "\"filename\": " + System.Text.Json.JsonSerializer.Serialize(name)));

        Assert.Equal(loaded, BiomePresetFile.Load(path).Name);
    }

    [Fact]
    public void A_preset_saved_in_the_current_format_reads_back_the_same()
    {
        using var folder = new TemporaryFolder();
        string path = folder.File("preset.json");
        Biome original = BiomePresetFile.Load(SavedByPython);

        BiomePresetFile.Save(original, path);

        Assert.True(original.HasSameContentAs(BiomePresetFile.Load(path)));
        SameText.AssertFilesEqual(SavedByPython, path);
    }

    [Fact]
    public void Every_preset_that_ships_with_PLUMGEN_loads_completely()
    {
        string[] presets = Directory.GetFiles(RepoFiles.PathOf("Content", "_Presets"), "*.json");
        Assert.NotEmpty(presets);

        foreach (string preset in presets)
        {
            Biome biome = BiomePresetFile.Load(preset);

            using JsonDocument json = JsonDocument.Parse(File.ReadAllText(preset));
            Assert.Equal(json.RootElement.GetProperty("filename").GetString(), biome.Name);
            Assert.Equal(json.RootElement.GetProperty("all_landmarks_lists").GetArrayLength(), biome.Landmarks.Count);
            Assert.Equal(json.RootElement.GetProperty("all_detail_obj_lists").GetArrayLength(), biome.DetailObjects.Count);
        }
    }

    [Fact]
    public void Values_saved_as_JSON_numbers_or_booleans_are_read_too()
    {
        // use defaults for incomplete legacy props.
        using var folder = new TemporaryFolder();
        string path = folder.File("preset.json");
        File.WriteAllText(path, """
            {"filename": "BIOMES/TEST", "all_distant_obj_lists": [], "all_landmarks_lists": [], "all_objects_lists": [],
             "all_detail_obj_lists": [["Instanced", "MODELS/GRASS.SCENE.MBIN", "GRASS", 0, 128, 0, 40, 0.5, 1, 1, 1, 0,
                                       0, 180, 0, 0, true, true, false, true, 0.2, 0.3, 0.3, 1, "DetailObjects", []]]}
            """);

        Prop grass = BiomePresetFile.Load(path).DetailObjects[0];

        Assert.Equal(0.5, grass.MinScale);
        Assert.True(grass.CreaturesCanEat);
        Assert.False(grass.IsFloatingIsland);
    }

    [Fact]
    public void A_wrong_value_says_where_it_is()
    {
        using var folder = new TemporaryFolder();
        string path = folder.File("preset.json");
        File.WriteAllText(path, File.ReadAllText(SavedByPython).Replace("\"0.086\"", "\"lots\""));

        var error = Assert.Throws<FormatException>(() => BiomePresetFile.Load(path));

        Assert.Contains("'lots'", error.Message);
    }
}
