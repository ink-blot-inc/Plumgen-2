using System.Text.Json;
using Plumgen.Core.Biomes;
using Plumgen.Core.Generation;
using Plumgen.GameFiles.Settings;

namespace Plumgen.GameFiles.Tests.Settings;

public class GenerationConfigSettingTests
{
    private static UserSettings From(string json)
    {
        using var folder = new TemporaryFolder();
        string path = Path.Combine(folder.Path, "user_settings.json");
        File.WriteAllText(path, json);
        return UserSettings.Load(path);
    }

    [Fact]
    public void No_setting_means_Medium_Density_shown_at_start()
    {
        GenerationConfig config = GenerationConfigSetting.Read(From("{}"));

        Assert.Equal("medium", config.Preset);
        Assert.Null(config.CustomSlots);
        Assert.True(config.ShowAtStart);
        Assert.Equal(4, config.Slots[PropCategory.Landmarks].Count);
    }

    [Fact]
    public void A_custom_density_is_read_forgivingly_and_written_back_in_the_same_format()
    {
        UserSettings settings = From("""
            { "biome_gen_config": { "preset": "custom", "custom_slots": { "Landmarks": [ { "chance": "250", "match": 0 }, { "ruins": 1 }, "junk" ] } },
              "show_biome_gen_config_at_start": false, "pcbanks_path": "C:/Games" }
            """);

        GenerationConfig config = GenerationConfigSetting.Read(settings);
        Assert.Equal("custom", config.Preset);
        Assert.False(config.ShowAtStart);
        Assert.Equal([new GenerationSlot(100, false, false), new GenerationSlot(100, true, true)], config.Slots[PropCategory.Landmarks]);
        Assert.Empty(config.Slots[PropCategory.Objects]);

        GenerationConfigSetting.Write(settings, config);
        GenerationConfig again = GenerationConfigSetting.Read(settings);
        Assert.Equal(config.Slots[PropCategory.Landmarks], again.Slots[PropCategory.Landmarks]);
        Assert.Equal("""{"chance":100,"match":false,"ruins":false}""",
            settings.OtherSettings["biome_gen_config"].GetProperty("custom_slots").GetProperty("Landmarks")[0].GetRawText());
        Assert.Equal("C:/Games", settings.PcbanksFolder); // the other settings stay
    }

    [Fact]
    public void The_old_format_with_the_slots_becomes_a_preset_or_a_custom_density()
    {
        string high = JsonSerializer.Serialize(new { Landmarks = new[] { new { chance = 50, match = true, ruins = false } } });

        GenerationConfig config = GenerationConfigSetting.Read(From($$"""{ "biome_gen_config": { "slots": {{high}} } }"""));

        Assert.Equal("custom", config.Preset);
        Assert.Equal([new GenerationSlot(50)], config.Slots[PropCategory.Landmarks]);
    }
}
