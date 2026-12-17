using System.Text.Json;
using Plumgen.GameFiles.Settings;

namespace Plumgen.GameFiles.Tests.Settings;

[Collection(UsesTheLog.Name)] // load() writes to the log
public class UserSettingsTests
{
    [Fact]
    public void Reads_the_Python_apps_empty_settings_file()
    {
        UserSettings settings = UserSettings.Load(RepoFiles.PathOf("tests", "Fixtures", "EMPTY_user_settings.json"));

        Assert.Equal("v1.4.0", settings.LatestPlumgenVersion);
        Assert.Equal("", settings.MbinCompilerVersion);
        Assert.False(settings.HasPcbanksFolder);
    }

    [Fact]
    public void Saving_keeps_the_settings_this_version_doesnt_use()
    {
        // simulate settings saved by an earlier version, including an unknown nested object.
        using var folder = new TemporaryFolder();
        string path = folder.File("user_settings.json");
        File.WriteAllText(path, """
            {"latest_plum_version":"v1.4.0","latest_mbc_version":"","pcbanks_path":"USER_MUST_SELECT_PCBANKS",
             "biome_gen_config":{"density":"medium","options":[1,true]}}
            """);
        using JsonDocument before = JsonDocument.Parse(File.ReadAllText(path));

        UserSettings.Load(path).Save(path);

        using JsonDocument after = JsonDocument.Parse(File.ReadAllText(path));
        Assert.True(JsonElement.DeepEquals(before.RootElement, after.RootElement),
            $"The settings changed when saved:\n{after.RootElement}");
    }

    [Theory]
    [InlineData(@"\\server\share\PCBANKS")]
    [InlineData("//server/share/PCBANKS")]
    public void Saved_network_paths_are_never_probed(string path)
    {
        Assert.False(new UserSettings { PcbanksFolder = path }.HasPcbanksFolder);
    }

    [Fact]
    public void Saved_settings_are_read_back_the_same()
    {
        using var folder = new TemporaryFolder();
        string path = folder.File("user_settings.json");
        var settings = new UserSettings { MbinCompilerVersion = "v7.04.1-pre3", PcbanksFolder = @"D:\Games\NMS\GAMEDATA\PCBANKS" };

        settings.Save(path);
        UserSettings readBack = UserSettings.Load(path);

        Assert.Equal("v7.04.1-pre3", readBack.MbinCompilerVersion);
        Assert.Equal(@"D:\Games\NMS\GAMEDATA\PCBANKS", readBack.PcbanksFolder);
        Assert.True(readBack.HasPcbanksFolder);
    }

    [Fact]
    public void Automatic_checks_default_to_on_and_respect_the_saved_opt_out()
    {
        using var folder = new TemporaryFolder();
        string path = folder.File("settings.json");
        var settings = UserSettings.Load(path);
        Assert.False(settings.DisableCompilerUpdateChecks);
        settings.DisableCompilerUpdateChecks = true;
        settings.Save(path);
        Assert.True(UserSettings.Load(path).DisableCompilerUpdateChecks);
    }

    [Fact]
    public void A_missing_file_gives_the_defaults()
    {
        using var folder = new TemporaryFolder();

        UserSettings settings = UserSettings.Load(folder.File("user_settings.json"));

        Assert.Equal(UserSettings.NoPcbanksFolder, settings.PcbanksFolder);
        Assert.Empty(settings.OtherSettings);
    }

    [Fact]
    public void A_broken_file_disables_network_checks_and_is_kept_as_a_copy()
    {
        using var folder = new TemporaryFolder();
        string path = folder.File("user_settings.json");
        File.WriteAllText(path, "{ this isn't JSON");

        UserSettings settings = UserSettings.Load(path);

        Assert.Equal("", settings.MbinCompilerVersion);
        Assert.True(settings.DisableCompilerUpdateChecks);
        Assert.Equal("{ this isn't JSON", File.ReadAllText(folder.File("user_settings.broken.json")));
    }
}
