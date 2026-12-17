using Plumgen.Core.Validation;
using Plumgen.GameFiles.Settings;

namespace Plumgen.GameFiles.Tests.Settings;

public class ValidationSettingsSettingTests
{
    private static UserSettings From(string json)
    {
        using var folder = new TemporaryFolder();
        string path = folder.File("user_settings.json");
        File.WriteAllText(path, json);
        return UserSettings.Load(path);
    }

    [Fact]
    public void Reads_the_Python_apps_settings_forgivingly()
    {
        UserSettings settings = From("""
            { "validate_params": { "tree_variety.amount": 150.0, "leaning.amount": "20", "upright.max_tilt": 999,
                                   "no.such_setting": 1, "constrain.size": "lots", "improved_grass.height": 0.5 } }
            """);

        ValidationSettings validation = ValidationSettingsSetting.Read(settings);

        Assert.Equal(22.5, validation["tree_variety.distant_oak"]); // 150% of 15%
        Assert.Equal(100, validation["tree_variety.medium"]); // capped at certainty
        Assert.Equal(10, validation["leaning.mouth_rock"]);
        Assert.Equal(6, validation["leaning.other"]);
        Assert.Equal(45, validation["upright.max_tilt"]); // kept within range
        Assert.Equal(3, validation["constrain.size"]); // not a number: the default
        // only real changes are kept (0.5 is the default)
        Assert.DoesNotContain("improved_grass.height", validation.Changed.Keys);
        Assert.DoesNotContain("no.such_setting", validation.Changed.Keys);
        Assert.DoesNotContain(validation.Changed.Keys, key => key.EndsWith(".amount", StringComparison.Ordinal));
        ValidationSettingsSetting.Write(settings, validation);
        Assert.Equal(validation.Changed, ValidationSettingsSetting.Read(settings).Changed);
    }

    [Fact]
    public void Saves_only_the_changed_numbers_and_reads_them_back()
    {
        UserSettings settings = From("""{ "pcbanks_path": "X" }""");
        var changed = new ValidationSettings(new Dictionary<string, double> { ["giant_trees.size"] = 50, ["improved_grass.height"] = 0.5 });

        ValidationSettingsSetting.Write(settings, changed);

        Assert.Equal("""{"giant_trees.size":50}""", settings.OtherSettings["validate_params"].GetRawText());
        Assert.Equal(50, ValidationSettingsSetting.Read(settings)["giant_trees.size"]);
    }

    [Fact]
    public void No_saved_settings_gives_the_defaults()
    {
        ValidationSettings validation = ValidationSettingsSetting.Read(From("{}"));

        Assert.Empty(validation.Changed);
        Assert.Equal(33, validation["add_trees.landmark_chance"]);
    }
}
