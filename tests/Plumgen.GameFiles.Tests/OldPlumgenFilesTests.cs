using Plumgen.GameFiles.Settings;

namespace Plumgen.GameFiles.Tests;

/// <summary>'copy from an older plumgen...'.</summary>
public class OldPlumgenFilesTests
{
    [Fact]
    public void Copies_the_presets_and_templates_without_overwriting()
    {
        using var temporary = new TemporaryFolder();
        var folders = new AppFolders(temporary.Path);
        Directory.CreateDirectory(folders.Presets);
        string mine = Path.Combine(folders.Presets, "Foundation_Lushobjectsfull.json");
        File.WriteAllText(mine, "mine");
        int presets = Directory.EnumerateFiles(RepoFiles.PathOf("Content", "_Presets")).Count();
        int templates = Directory.EnumerateFiles(RepoFiles.PathOf("Content", "_Biome Templates")).Count();

        Assert.True(OldPlumgenFiles.IsPlumgenFolder(RepoFiles.Content));
        OldPlumgenCopy copy = OldPlumgenFiles.Copy(RepoFiles.Content, folders, new UserSettings());

        Assert.Equal(presets - 1, copy.Presets);
        Assert.Equal(templates, copy.Templates);
        Assert.Equal("mine", File.ReadAllText(mine));
        Assert.Null(copy.PcbanksFolder);
    }

    [Theory]
    [InlineData("_Presets", "Resources")]
    [InlineData("Presets", "AppData")]
    public void Takes_the_PCBANKS_folder_if_none_is_saved_yet(string presets, string data)
    {
        using var temporary = new TemporaryFolder();
        string old = Path.Combine(temporary.Path, "old");
        string pcbanks = Path.Combine(temporary.Path, "PCBANKS");
        Directory.CreateDirectory(Path.Combine(old, presets));
        Directory.CreateDirectory(Path.Combine(old, data));
        Directory.CreateDirectory(pcbanks);
        new UserSettings { PcbanksFolder = pcbanks }.Save(Path.Combine(old, data, "user_settings.json"));
        var settings = new UserSettings();
        var mine = new UserSettings { PcbanksFolder = Path.Combine(temporary.Path) };

        OldPlumgenFiles.Copy(old, new AppFolders(Path.Combine(temporary.Path, "new")), settings);
        OldPlumgenFiles.Copy(old, new AppFolders(Path.Combine(temporary.Path, "new")), mine);

        Assert.Equal(pcbanks, settings.PcbanksFolder);
        Assert.Equal(temporary.Path, mine.PcbanksFolder); // already had one: kept
    }

    [Fact]
    public void Any_other_folder_isnt_a_PLUMGEN_folder()
    {
        using var temporary = new TemporaryFolder();
        Assert.False(OldPlumgenFiles.IsPlumgenFolder(temporary.Path));
    }
}
