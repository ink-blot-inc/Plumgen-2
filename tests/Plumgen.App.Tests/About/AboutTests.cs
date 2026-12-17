using Plumgen.App.About;
using Plumgen.App.Shell;
using Plumgen.Core;
using Plumgen.GameFiles;
using Plumgen.GameFiles.Tests;

namespace Plumgen.App.Tests.About;

public sealed class AboutTests : IDisposable
{
    private readonly TemporaryFolder _appFolder = new();
    private readonly FakeDialogs _dialogs = new();
    private readonly SettingsStore _settings = SettingsStore.InMemory();
    private readonly AppFolders _folders;

    public AboutTests()
    {
        _folders = new AppFolders(Path.Combine(_appFolder.Path, "Documents"), Path.Combine(_appFolder.Path, "Data"), Path.Combine(_appFolder.Path, "Program"));
    }

    public void Dispose() => _appFolder.Dispose();

    private AboutViewModel Make() => new(_folders, _dialogs, _settings);

    [Fact]
    public void Shows_the_version_the_folders_and_the_third_party_notices()
    {
        AboutViewModel about = Make();

        Assert.StartsWith("PLUMGEN ", about.Title, StringComparison.Ordinal);
        Assert.Equal(_folders.UserFiles, about.UserFilesFolder);
        Assert.DoesNotContain("Velopack", about.Notices, StringComparison.Ordinal);
        Assert.Contains("HGPAKtool", about.Notices, StringComparison.Ordinal);
        Assert.Contains("not affiliated with, endorsed, sponsored or approved by Hello Games", about.Disclaimer, StringComparison.Ordinal);

        about.OpenUserFilesCommand.Execute(null);
        about.OpenAppDataCommand.Execute(null);
        Assert.Equal([_folders.UserFiles, _folders.AppData], _dialogs.Opened);
    }

    [Fact]
    public void About_includes_the_complete_distributed_notices()
    {
        string notices = Make().Notices;
        Assert.Equal(File.ReadAllText(RepoFiles.PathOf("THIRD-PARTY-NOTICES.txt")), notices);
        foreach (string component in new[] { "MicroCom.Runtime", "Tmds.DBus.Protocol", "Plumgen Orbit",
            "Roboto Light", "MT19937", "SkiaSharp and HarfBuzzSharp", ".NET runtime and apphost" })
        {
            Assert.Contains(component, notices, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task Copies_presets_and_templates_from_an_older_PLUMGEN()
    {
        AboutViewModel about = Make();
        _dialogs.AnswerFolder(_appFolder.Path).AnswerFolder(RepoFiles.Content);

        await about.CopyFromOldPlumgenCommand.ExecuteAsync(null); // not a plumgen folder
        Assert.StartsWith("No presets or templates folder found", about.Message, StringComparison.Ordinal);

        await about.CopyFromOldPlumgenCommand.ExecuteAsync(null); // legacy folder names
        int presets = Directory.EnumerateFiles(RepoFiles.PathOf("Content", "_Presets")).Count();
        Assert.StartsWith($"Copied {presets} presets and ", about.Message, StringComparison.Ordinal);
        Assert.Equal(presets, Directory.EnumerateFiles(_folders.Presets).Count());
    }

    [Fact]
    public void Folder_shortcuts_open_the_workspace_and_explain_missing_game_files()
    {
        _folders.CreateMissingFolders();
        AboutViewModel about = Make();
        about.OpenFolderCommand.Execute("Exports");
        Assert.Equal([_folders.ExportedMods], _dialogs.Opened);
        about.OpenFolderCommand.Execute("Biomes");
        Assert.Contains("first export", about.Message, StringComparison.Ordinal);
        Directory.CreateDirectory(_folders.VanillaBiomes);
        about.OpenFolderCommand.Execute("Biomes");
        Assert.Equal(_folders.VanillaBiomes, _dialogs.Opened.Last());
    }

    [Fact]
    public async Task The_main_window_opens_it()
    {
        var main = new MainWindowViewModel(new Project(), _folders, new StatusBarViewModel(), _dialogs, _settings);

        await main.AboutCommand.ExecuteAsync(null);

        Assert.Single(_dialogs.AboutsShown);
    }
}
