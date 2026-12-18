using System.Net;
using System.Security.Cryptography;
using System.Text;
using Plumgen.App.Dialogs;
using Plumgen.App.Export;
using Plumgen.App.Shell;
using Plumgen.Core;
using Plumgen.Core.Biomes;
using Plumgen.Core.Common;
using Plumgen.Core.Planets;
using Plumgen.GameFiles;
using Plumgen.GameFiles.Export;
using Plumgen.GameFiles.GameData;
using Plumgen.GameFiles.MbinCompiler;
using Plumgen.GameFiles.Tests;

namespace Plumgen.App.Tests.Export;

/// <summary>exercises the export prompts, progress and results. file-level tests cover the generated output.</summary>
public sealed class ExportTests : IDisposable
{
    private const string Version = "v7.04.1";

    // the vanilla files a small project needs (the real folder is 80 mb)
    private static readonly string[] VanillaFiles =
    [
        "metadata/simulation/solarsystem/BIOMES/biomefilenames.MXML",
        "metadata/simulation/solarsystem/BIOMES/objects/rare/underwaterspheres.MXML",
        "metadata/simulation/solarsystem/BIOMES/barren/barrenbiome.MXML",
        "metadata/simulation/solarsystem/BIOMES/lush/lushbiome.MXML",
    ];

    private readonly TemporaryFolder _appFolder = new();
    private readonly AppFolders _folders;
    private readonly Project _project = new();
    private readonly StatusBarViewModel _status = new();
    private readonly FakeDialogs _dialogs = new();
    private readonly SettingsStore _settings = SettingsStore.InMemory();
    private readonly FakeWeb _web = new();
    private readonly CompilingMbinCompiler _mbinCompiler = new();
    private readonly ExportViewModel _export;

    public ExportTests()
    {
        _folders = new AppFolders(_appFolder.Path);
        foreach (string file in VanillaFiles)
        {
            string target = Path.Combine(_folders.VanillaMxmls, file);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(Path.Combine(RepoFiles.Vanilla, file), target);
        }
        Directory.CreateDirectory(_folders.Tools);
        File.WriteAllText(_folders.CompilerLibrary(Version), "");
        _settings.Settings.MbinCompilerVersion = Version;
        _web.Release(Version);

        // complete assignments for both sub-biomes and all 17 planet types avoid export warnings.
        var biome = new Biome("Biomes/My Mod/Biome 1");
        biome.Landmarks.Add(new Prop { ModelPath = "MODELS/PLANETS/BIOMES/COMMON/BUILDINGS/BUILDING.SCENE.MBIN", Placement = "FLORACLUMP" });
        _project.Biomes.Add(biome);
        _project.Spawner = VanillaSpawner.Load();
        _project.Spawner.SubBiomes.RemoveAll(subBiome => !subBiome.Filename.EndsWith(@"barren\barrenbiome.MXML", StringComparison.Ordinal) &&
                                                         !subBiome.Filename.EndsWith(@"lush\lushbiome.MXML", StringComparison.Ordinal));
        foreach (TileTypeRow row in _project.Spawner.SubBiomes.SelectMany(subBiome => subBiome.TileTypes))
        {
            SpawnerEdits.AddBiomes(row, _project.Biomes);
        }

        var services = new ExportServices { MbinCompiler = (_, _) => _mbinCompiler, Updates = new MbinCompilerUpdates(new HttpClient(_web)) };
        _export = new ExportViewModel(_project, _folders, _status, _dialogs, _settings, services, new PythonRandom(1), () => new DateTime(2026, 10, 27, 23, 15, 0));
    }

    public void Dispose() => _appFolder.Dispose();

    private string[] Titles() => _dialogs.Asked.Select(question => question.Title).ToArray();

    [Fact]
    public async Task Exports_both_mods_and_says_where()
    {
        _dialogs.Answer(1).Answer(0); // skip game updates and open the exported folder.

        Assert.True(await _export.ExportAsync());

        Assert.Equal(["Game Updated Since Last Export?", "New Mod Saved!"], Titles());
        string root = Path.Combine(_folders.ExportedMods, "New Mod 2026-10-27 231500");
        Assert.Equal(root, _export.ResultFolder);
        Assert.True(File.Exists(Path.Combine(root, "Ready to Install", "Planets_", "metadata/simulation/solarsystem/BIOMES/MY_MOD/BIOME_1.MBIN")));
        Assert.True(File.Exists(Path.Combine(root, "Ready to Install", "Spawner_", "metadata/simulation/solarsystem/BIOMES/biomefilenames.EXML")));
        Assert.Equal([Path.Combine(root, "Ready to Install")], _dialogs.Opened);
        Assert.Equal("Export finished: 'Planets_' and 'Spawner_' are in 'Exports'.", _status.Message);
        Assert.False(_export.IsExporting);
        Assert.StartsWith($"Saved to: {root}", _export.ResultText, StringComparison.Ordinal);
        _export.OpenSourceCommand.Execute(null);
        _export.OpenInstallCommand.Execute(null);
        _export.OpenFolderCommand.Execute(null);
        Assert.Equal([Path.Combine(root, "Source Files"), Path.Combine(root, "Ready to Install"), root], _dialogs.Opened.Skip(1));
    }

    [Fact]
    public async Task A_failed_compile_keeps_source_and_clears_the_previous_install_shortcut()
    {
        _dialogs.Answer(1).Answer(1);
        Assert.True(await _export.ExportAsync());
        Assert.NotNull(_export.InstallFolder);

        _mbinCompiler.ExitCode = 2;
        Assert.False(await _export.ExportAsync());

        Assert.Equal("Mod Not Compiled", Titles()[^1]);
        Assert.True(_status.IsError);
        Assert.Contains("exit code 2", _export.ResultText, StringComparison.Ordinal);
        Assert.Null(_export.InstallFolder);
        Assert.False(Directory.Exists(Path.Combine(_export.ResultFolder!, "Ready to Install")));
        _export.OpenInstallCommand.Execute(null);
        _export.OpenSourceCommand.Execute(null);
        Assert.Equal(Path.Combine(_export.ResultFolder!, "Source Files"), Assert.Single(_dialogs.Opened));
    }

    [Fact]
    public async Task Batch_summary_counts_only_compiled_mods_and_clears_single_export_shortcuts()
    {
        _dialogs.Answer(1).Answer(1);
        Assert.True(await _export.ExportAsync());
        AddModToImport("BIOMES");
        AddModToImport("BIOMES2");
        _mbinCompiler.ExitCode = 2;
        _dialogs.Answer(0).Answer(1);
        await SeveralMods().RunAsync();

        Assert.Equal("No Mods Updated", Titles()[^1]);
        Assert.Contains("Updated 0 of 2 mods.", _export.ResultText, StringComparison.Ordinal);
        Assert.DoesNotContain("Ready to Install", _export.ResultText, StringComparison.Ordinal);
        Assert.Null(_export.InstallFolder);
        Assert.Null(_export.SourceFolder);
        Assert.Equal(_folders.ExportedMods, _export.ResultFolder);
    }

    [Fact]
    public async Task MBINCompiler_and_the_game_are_checked_once()
    {
        _dialogs.Answer(1).Answer(1).Answer(1);

        await _export.ExportAsync();
        await _export.ExportAsync();

        Assert.Equal(["Game Updated Since Last Export?", "New Mod Saved!", "New Mod Saved!"], Titles());
        Assert.Equal(2, Directory.GetDirectories(_folders.ExportedMods).Length); // same timestamp, separate exports
        Assert.Single(_web.Requests);
    }

    [Theory]
    [InlineData("", "Spawner_", "Me", "Please enter a name for the Biomes mod.")]
    [InlineData("a/b", "Spawner_", "", "The Biomes mod name " + ExportChecks.NameRules)]
    [InlineData("Planets_", "", "", "Please enter a name for the Spawner mod.")]
    [InlineData("Planets_", "Spawner_", "Me!", "The author name " + ExportChecks.NameRules)]
    public async Task Names_that_cant_be_folder_names_are_refused(string biomes, string spawner, string author, string message)
    {
        _export.BiomesName = biomes;
        _export.SpawnerName = spawner;
        _export.Author = author;

        Assert.False(await _export.ExportAsync());

        Assert.Equal(message, Assert.Single(_dialogs.Asked).Message);
        Assert.False(Directory.Exists(_folders.ExportedMods));
    }

    [Fact]
    public void The_preview_shows_the_folders_with_the_author()
    {
        _export.Author = "Me";
        Assert.Equal("Will create:  'Planets_ by Me'  and  'Spawner_ by Me'", _export.Preview);

        _export.SpawnerName = "Planets_";
        Assert.Equal("Will create:  'Planets_ by Me'", _export.Preview);
    }

    [Fact]
    public async Task A_warning_can_stop_the_export()
    {
        _project.Spawner.PlanetTypes.RemoveAt(0);
        _dialogs.Answer(1); // decline export after the warning.

        Assert.False(await _export.ExportAsync());

        Assert.Equal(["This Mod Would Crash the Game"], Titles());
        Assert.Equal("Export cancelled.", _status.Message);
        Assert.Empty(_web.Requests);
    }

    [Fact]
    public async Task Biomes_using_custom_HQ_trees_are_asked_about_if_the_trees_arent_exported()
    {
        _project.Biomes[0].Landmarks.Add(new Prop { ModelPath = "CUSTOMMODELS/TREES_PRISM/MODELS/PLANETS/BIOMES/HQLUSH/HQTREES/HQTREEREF.SCENE.MBIN", Placement = "FLORACLUMP" });
        _dialogs.Answer(1);

        Assert.False(await _export.ExportAsync());

        Assert.Equal("Custom HQ Trees Not Exported", Assert.Single(_dialogs.Asked).Title);
        Assert.Contains("Biome 1", _dialogs.Asked[0].Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Without_GitHub_it_asks_whether_to_export_anyway()
    {
        _web.Offline = true;
        _dialogs.Answer(0).Answer(1); // accept the warning and dismiss the success dialog.

        Assert.True(await _export.ExportAsync());

        Assert.Equal(["Can't Check for MBINCompiler Updates", "New Mod Saved!"], Titles());
    }

    [Fact]
    public async Task Opting_out_allows_offline_export_and_manual_checks()
    {
        Assert.True(_export.CheckCompilerAutomatically);
        _export.CheckCompilerAutomatically = false;
        _dialogs.Answer(1).Answer(1);
        Assert.True(await _export.ExportAsync());
        Assert.Empty(_web.Requests);
        await _export.CheckCompilerCommand.ExecuteAsync(null);
        Assert.Equal(MbinCompilerUpdates.LatestRelease, Assert.Single(_web.Requests));
        Assert.Contains("up to date", _status.Message, StringComparison.Ordinal);
        Assert.True(_settings.Settings.DisableCompilerUpdateChecks);
    }

    [Fact]
    public async Task First_run_offline_needs_an_explicit_check_and_consent()
    {
        RemoveMbinCompiler();
        _export.CheckCompilerAutomatically = false;
        Assert.False(await _export.ExportAsync());
        Assert.Empty(_web.Requests);
        Assert.Contains("Check now", _status.Message, StringComparison.Ordinal);
        _dialogs.Answer(1);
        await _export.CheckCompilerCommand.ExecuteAsync(null);
        Assert.Single(_web.Requests);
        Assert.Empty(_settings.Settings.MbinCompilerVersion);
        _dialogs.Answer(0);
        await _export.CheckCompilerCommand.ExecuteAsync(null);
        Assert.Equal(Version, _settings.Settings.MbinCompilerVersion);
        Assert.Equal(FakeWeb.Program, File.ReadAllBytes(_folders.CompilerLibrary(Version)));
        Assert.Equal(Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(FakeWeb.Program)), _settings.Settings.MbinCompilerSha256);
        Assert.NotNull(ExportServices.Real().InstalledCompiler(_folders, _settings.Settings));
        Assert.False(_export.CheckCompilerAutomatically);
        Assert.Empty(_dialogs.FoldersAsked);
    }

    [Fact]
    public async Task A_newer_MBINCompiler_is_downloaded_and_used()
    {
        _web.Release("v7.10.0");
        // accept the download and dismiss the result. no game folder has been selected.
        _dialogs.Answer(0).Answer(0).Answer(1);

        Assert.True(await _export.ExportAsync());

        Assert.Equal(["MBINCompiler Update Available", "MBINCompiler Update", "New Mod Saved!"], Titles());
        Assert.Equal("v7.10.0", _settings.Settings.MbinCompilerVersion);
        Assert.Equal(FakeWeb.Program, File.ReadAllBytes(_folders.CompilerLibrary("v7.10.0")));
        Assert.Single(_dialogs.FoldersAsked);
    }

    [Fact]
    public async Task Missing_vanilla_files_stop_the_export_and_say_how_to_get_them()
    {
        File.Delete(Path.Combine(_folders.VanillaMxmls, VanillaFiles[0]));
        string pcbanks = Directory.CreateDirectory(Path.Combine(_appFolder.Path, "game", "PCBANKS")).FullName;
        _dialogs.Answer(0).AnswerFolder(pcbanks); // a needed file is gone: extracted again, from a pcbanks without it

        Assert.False(await _export.ExportAsync());

        Assert.Equal("PLUMGEN Needs Your Game's Files", Titles()[0]);
        Assert.Equal("Vanilla Game Files Missing", Titles()[^1]);
        Assert.Contains("biomefilenames.MXML", _dialogs.Asked[^1].Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_custom_sub_biome_starts_from_the_imported_file_if_its_up_to_date()
    {
        var mine = new SubBiome(@"_BIOMES Xmls Folder Goes Here\BIOMES\MyMod\mybiome.MXML");
        mine.TileTypes.Add(new TileTypeRow("Base", 1) { ObjectFiles = { SpawnerReferences.PathOf("Biomes/My Mod/Biome 1") } });
        _project.Spawner.SubBiomes.Add(mine);
        string imported = Path.Combine(_folders.BiomesToImport, "biomes", "mymod", "MyBiome.MXML");
        Directory.CreateDirectory(Path.GetDirectoryName(imported)!);
        File.Copy(Path.Combine(_folders.VanillaMxmls, VanillaFiles[2]), imported);
        _dialogs.Answer(1).Answer(0).Answer(1); // skip the game update and confirm that the custom files are current.

        Assert.True(await _export.ExportAsync());

        Assert.Equal(["Game Updated Since Last Export?", "Custom Sub-Biome File Found", "New Mod Saved!"], Titles());
        Assert.True(File.Exists(Path.Combine(_export.ResultFolder!, "Ready to Install", "Spawner_", "metadata/simulation/solarsystem/BIOMES/MyMod/mybiome.EXML")));
    }

    [Fact]
    public async Task An_outdated_custom_sub_biome_starts_from_a_picked_vanilla_one()
    {
        var mine = new SubBiome(@"_BIOMES Xmls Folder Goes Here\BIOMES\MyMod\mybiome.MXML");
        _project.Spawner.SubBiomes.Add(mine);
        string imported = Path.Combine(_folders.BiomesToImport, "BIOMES", "MyMod", "mybiome.MXML");
        Directory.CreateDirectory(Path.GetDirectoryName(imported)!);
        File.WriteAllText(imported, "outdated");
        _dialogs.Answer(1).Answer(1).Answer(1).Pick("metadata/simulation/solarsystem/BIOMES/lush/lushbiome.MXML");

        Assert.True(await _export.ExportAsync());

        Assert.Equal(["metadata/simulation/solarsystem/BIOMES/barren/barrenbiome.MXML", "metadata/simulation/solarsystem/BIOMES/lush/lushbiome.MXML"],
            Assert.Single(_dialogs.PicksAsked).Items);
        Assert.True(File.Exists(Path.Combine(_export.ResultFolder!, "Ready to Install", "Spawner_", "metadata/simulation/solarsystem/BIOMES/MyMod/mybiome.EXML")));
    }

    [Fact]
    public void The_checklist_says_its_ready()
    {
        _export.RefreshChecklist();

        Assert.Equal(["1 biome to export.", "All biomes have placements. The planet settings are complete."],
            _export.Checklist.Select(item => item.Text));
        Assert.All(_export.Checklist, item => Assert.True(item.IsOk));
    }

    [Fact]
    public void The_checklist_shows_what_would_go_wrong_and_where_to_fix_it()
    {
        _project.Biomes.Add(new Biome("Biomes/My Mod/Lonely"));
        int? step = null;
        _export.StepRequested += s => step = s;

        _export.RefreshChecklist();

        ChecklistItem problem = _export.Checklist.Single(item => !item.IsOk);
        Assert.Equal("1 biome isn't on any planet, so it won't appear in game: Lonely.", problem.Text);
        Assert.Equal("⚠", problem.Mark);
        Assert.Equal("Go to step 2", problem.StepLink);
        _export.GoToStepCommand.Execute(problem.Step);
        Assert.Equal(2, step);
    }

    [Fact]
    public async Task Without_dotNET_the_export_says_what_to_install_and_writes_nothing_if_cancelled()
    {
        _mbinCompiler.ChecksWithoutDotNet = int.MaxValue;
        _dialogs.Answer(1).Answer(2); // skip the game update and cancel the next prompt.

        Assert.False(await _export.ExportAsync());

        Assert.Equal(["Game Updated Since Last Export?", ".NET 8 Runtime Needed"], Titles());
        Question question = _dialogs.Asked[1];
        Assert.Equal(".NET 8 Runtime Needed", question.Title);
        Assert.Equal(["Open Download Page", "Try Again", "Cancel"], question.Buttons);
        Assert.False(Directory.Exists(_folders.ExportedMods)); // verify that cancellation leaves no partial output.
        Assert.Contains(".NET 8 Runtime", _status.Message);
        Assert.Contains(_export.Checklist, item => item.Url == MissingDotNet.DownloadPage); // and step 3 keeps saying so
    }

    [Fact]
    public async Task Installing_dotNET_while_PLUMGEN_is_open_then_Try_Again_exports()
    {
        _mbinCompiler.ChecksWithoutDotNet = 1;
        _dialogs.Answer(1).Answer(0).Answer(1).Answer(1); // skip the update, open the runtime download page, retry and dismiss the result.

        Assert.True(await _export.ExportAsync());

        Assert.Equal(["Game Updated Since Last Export?", ".NET 8 Runtime Needed", ".NET 8 Runtime Needed", "New Mod Saved!"], Titles());
        Assert.Equal([MissingDotNet.DownloadPage], _dialogs.Opened);
        Assert.DoesNotContain(_export.Checklist, item => item.HasUrl);
    }

    [Fact]
    public async Task When_PLUMGEN_starts_a_missing_dotNET_shows_in_the_checklist()
    {
        _mbinCompiler.ChecksWithoutDotNet = int.MaxValue;

        DotNetCheck check = await _export.CheckDotNetAsync(() => MissingDotNet);
        Assert.Equal(int.MaxValue, _mbinCompiler.ChecksWithoutDotNet);

        Assert.True(check.DotNetMissing);
        ChecklistItem item = Assert.Single(_export.Checklist, item => item.HasUrl);
        Assert.False(item.IsOk);
        Assert.Contains(".NET 8 Runtime", item.Text);
        Assert.Empty(_dialogs.Asked); // suppress the prompt on the next attempt.
    }

    // a new install: no mbincompiler yet

    private void RemoveMbinCompiler()
    {
        File.Delete(_folders.CompilerLibrary(Version));
        _settings.Settings.MbinCompilerVersion = "";
    }

    [Fact]
    public async Task The_first_export_downloads_MBINCompiler()
    {
        RemoveMbinCompiler();
        _web.Release("v7.10.0");
        _dialogs.Answer(0).Answer(1); // download the compiler with the game files already extracted.

        Assert.True(await _export.ExportAsync());

        Assert.Equal(["Download MBINCompiler?", "New Mod Saved!"], Titles());
        Assert.Contains("github.com/monkeyman192/MBINCompiler", _dialogs.Asked[0].Message, StringComparison.Ordinal);
        Assert.Equal(FakeWeb.Program, File.ReadAllBytes(_folders.CompilerLibrary("v7.10.0")));
        Assert.Equal("v7.10.0", _settings.Settings.MbinCompilerVersion);
    }

    [Fact]
    public async Task Without_MBINCompiler_saying_no_to_the_download_stops_the_export()
    {
        RemoveMbinCompiler();
        _dialogs.Answer(1);

        Assert.False(await _export.ExportAsync());

        Assert.Equal(["Download MBINCompiler?"], Titles());
        Assert.Equal("Export cancelled: exporting needs MBINCompiler.", _status.Message);
        Assert.False(Directory.Exists(_folders.ExportedMods) && Directory.EnumerateFileSystemEntries(_folders.ExportedMods).Any());
    }

    [Fact]
    public async Task Without_MBINCompiler_and_offline_it_says_to_connect_and_export_again()
    {
        RemoveMbinCompiler();
        _web.Offline = true;
        _dialogs.Answer(0);

        Assert.False(await _export.ExportAsync());

        Assert.Equal(["Can't Download MBINCompiler"], Titles());
        Assert.Contains("MBINCompiler is required", _status.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Before_MBINCompiler_is_downloaded_the_checklist_still_says_if_NET_is_missing()
    {
        RemoveMbinCompiler();

        DotNetCheck check = await _export.CheckDotNetAsync(() => MissingDotNet);

        Assert.True(check.DotNetMissing);
        Assert.Contains(_export.Checklist, item => item.Text.Contains(".NET 8 Runtime", StringComparison.Ordinal));
    }

    // the first export: no game files yet

    private void RemoveVanillaFiles() => Directory.Delete(_folders.VanillaMxmls, recursive: true);

    [Fact]
    public async Task The_first_export_reads_the_game_files_from_the_players_game_without_asking_about_updates()
    {
        RemoveVanillaFiles();
        string pcbanks = Directory.CreateDirectory(Path.Combine(_appFolder.Path, "game", "PCBANKS")).FullName;
        _dialogs.Answer(0).AnswerFolder(pcbanks); // (explained) ok; the pcbanks folder

        Assert.False(await _export.ExportAsync()); // this empty pcbanks folder has no game files to extract

        Assert.Equal("PLUMGEN Needs Your Game's Files", Titles()[0]);
        Assert.DoesNotContain("Game Updated Since Last Export?", Titles());
        Assert.Equal(pcbanks, _settings.Settings.PcbanksFolder); // remembered for next time
        Assert.Equal("Vanilla Game Files Missing", Titles()[^1]);
        Assert.Contains("choose your game's PCBANKS folder", _dialogs.Asked[^1].Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Without_the_PCBANKS_folder_the_first_export_stops_and_says_why()
    {
        RemoveVanillaFiles();
        _dialogs.Answer(0).AnswerFolder(null);

        Assert.False(await _export.ExportAsync());

        Assert.Equal(["PLUMGEN Needs Your Game's Files"], Titles());
        Assert.Contains("needs your game's PCBANKS folder", _status.Message, StringComparison.Ordinal);
        Assert.False(Directory.Exists(_folders.ExportedMods) && Directory.EnumerateFileSystemEntries(_folders.ExportedMods).Any());
    }

    [Fact]
    public async Task Offline_the_first_export_still_reads_the_game_files()
    {
        RemoveVanillaFiles();
        _web.Offline = true;
        _dialogs.Answer(0).Answer(0).AnswerFolder(null); // continue past the warning and dismiss the explanation.

        Assert.False(await _export.ExportAsync());

        Assert.Equal(["Can't Check for MBINCompiler Updates", "PLUMGEN Needs Your Game's Files"], Titles());
        Assert.Single(_dialogs.FoldersAsked);
    }

    // 'advanced: bulk import & update' (from step 1)

    private SeveralModsUpdate SeveralMods(Action? showExport = null) =>
        new(_folders, _status, _dialogs, _export,
            () => Plumgen.Core.Validation.ValidationSettings.Defaults, new PythonRandom(1), showExport ?? (() => { }));

    private void AddModToImport(string folderName)
    {
        Tests.BuildBiomes.ImportTests.CopyFolder(RepoFiles.PathOf("tests", "Fixtures", "_BIOMES Xmls Folder Goes Here", "BIOMES"), Path.Combine(_folders.BiomesToImport, folderName));
    }

    [Fact]
    public async Task Several_mods_are_each_exported_as_their_own_mod()
    {
        AddModToImport("BIOMES");
        AddModToImport("BIOMES2");
        _export.Author = "Me";
        int shown = 0;
        _dialogs.Answer(0).Answer(1).Answer(1); // confirm both mods, skip the game update and dismiss the summary.

        await SeveralMods(() => shown++).RunAsync();

        Assert.Equal(["Bulk Import & Update?", "Game Updated Since Last Export?", "Mods Updated!"], Titles());
        Assert.Equal(1, shown); // step 3 shows the progress
        foreach (string mod in new[] { "BIOMES", "BIOMES2" })
        {
            string root = Path.Combine(_folders.ExportedMods, $"New Mod 2026-10-27 231500 {mod}");
            Assert.True(File.Exists(Path.Combine(root, "Credits.txt")));
            string mods = Path.Combine(root, "Ready to Install");
            Assert.True(File.Exists(Path.Combine(mods, $"Planets_{mod} by Me", "metadata/simulation/solarsystem/BIOMES/BARREN/BARRENOBJECTSFULL.MBIN")), mod);
            Assert.True(File.Exists(Path.Combine(mods, $"Spawner_{mod} by Me", "metadata/simulation/solarsystem/BIOMES/biomefilenames.EXML")), mod);
        }
        Assert.StartsWith("Updated 2 of 2 mods.", _dialogs.Asked[2].Message, StringComparison.Ordinal);
        Assert.Contains("✓ BIOMES2: 'Planets_BIOMES2 by Me' and 'Spawner_BIOMES2 by Me'", _export.ResultText, StringComparison.Ordinal);
        Assert.Equal("Biomes/My Mod/Biome 1", Assert.Single(_project.Biomes).Name); // the work in progress is untouched
        Assert.False(_export.IsExporting);
    }

    [Fact]
    public async Task Multiple_selected_roots_in_a_mod_share_one_bulk_export()
    {
        AddModToImport("Trees/metadata/simulation/solarsystem/BIOMES");
        string extra = Path.Combine(_folders.BiomesToImport, "Trees/extra/BIOMES/Lush");
        Directory.CreateDirectory(extra);
        File.Copy(Path.Combine(_folders.BiomesToImport, "Trees/metadata/simulation/solarsystem/BIOMES/barren/barrenobjectsfull.MXML"),
            Path.Combine(extra, "trees.MXML"));
        File.WriteAllText(Path.Combine(_folders.BiomesToImport, "Trees/skip.MBIN"), "bad header");
        _dialogs.Answer(0).Answer(1).Answer(1);

        await SeveralMods().RunAsync();

        Assert.Equal(2, Assert.Single(_dialogs.ImportReviews).Rows.Count(r => r.Checked == true));
        Assert.Contains("Updated 1 of 1 mods.", _export.ResultText);
        string output = Assert.Single(Directory.GetDirectories(_folders.ExportedMods));
        Assert.Single(Directory.GetFiles(output, "TREES.MBIN", SearchOption.AllDirectories));
        Assert.Single(Directory.GetFiles(output, "BARRENOBJECTSFULL.MBIN", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task An_empty_mod_is_flagged_in_review_and_skipped_before_export()
    {
        AddModToImport("BIOMES");
        Directory.CreateDirectory(Path.Combine(_folders.BiomesToImport, "EMPTY"));
        _dialogs.Answer(0).Answer(1).Answer(1);

        await SeveralMods().RunAsync();

        var review = Assert.Single(_dialogs.ImportReviews);
        Assert.Contains(review.Mods, mod => mod.Mod.Name == "EMPTY" && !mod.Readable);
        Assert.Equal("Mods Updated!", _dialogs.Asked[2].Title);
        Assert.Contains("Updated 1 of 1 mods.", _export.ResultText, StringComparison.Ordinal);
        Assert.False(Directory.Exists(Path.Combine(_folders.ExportedMods, "New Mod 2026-10-27 231500 EMPTY")));
    }

    [Fact]
    public async Task A_mod_that_would_crash_the_game_is_skipped()
    {
        AddModToImport("BIOMES");
        // an old planet-type list: fewer planet types than the game has
        string biomeFileNames = Path.Combine(_folders.BiomesToImport, "BIOMES", "biomefilenames.MXML");
        var xml = System.Xml.Linq.XDocument.Load(biomeFileNames);
        xml.Descendants("Property").First(p => (string?)p.Attribute("name") == "BiomeFiles").Elements().Last().Remove();
        xml.Save(biomeFileNames);
        _dialogs.Answer(0).Answer(1).Answer(1);

        await SeveralMods().RunAsync();

        Assert.Contains("✗ BIOMES: not exported: Only 16 of 17 planet types", _export.ResultText, StringComparison.Ordinal);
        Assert.Contains("Import it on its own to fix it in step 2.", _export.ResultText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Cancelled_before_it_starts_nothing_is_exported()
    {
        AddModToImport("BIOMES");
        _dialogs.Answer(1); // cancel the batch.

        await SeveralMods().RunAsync();

        Assert.Equal("No mods updated.", _status.Message);
        Assert.False(Directory.Exists(_folders.ExportedMods) && Directory.EnumerateFileSystemEntries(_folders.ExportedMods).Any());
    }

    [Fact]
    public void Each_mod_is_imported_on_its_own_and_made_exportable()
    {
        AddModToImport("BIOMES");
        AddModToImport("BIOMES2");

        ModToUpdate mod = SeveralModsUpdate.Prepare(_folders.BiomesToImport, "BIOMES2", Plumgen.GameFiles.Import.ImportGameVersion.WorldsPart2OrLater,
            Plumgen.Core.Validation.ValidationSettings.Defaults, new PythonRandom(1));

        Project project = Assert.IsType<Project>(mod.Project);
        Assert.Equal(2, project.Biomes.Count); // not 4: only this folder's
        Assert.Equal(17, project.Spawner.PlanetTypes.Count);
        Assert.Null(mod.Skipped);
    }

    private static readonly DotNetCheck MissingDotNet =
        new(true, "8", "https://aka.ms/dotnet-core-applaunch?framework=Microsoft.NETCore.App&framework_version=8.0.0&arch=x64");

    /// <summary>stands in for mbincompiler: each ".mxml" gets an ".mbin" next to it.</summary>
    private sealed class CompilingMbinCompiler : IMbinCompiler
    {
        public string LogFile => "fake.log";

        public int ExitCode { get; set; }

        /// <summary>number of failed runtime checks to simulate before the installation succeeds.</summary>
        public int ChecksWithoutDotNet { get; set; }

        public Task<DotNetCheck> CheckDotNetAsync(CancellationToken cancellation = default)
        {
            if (ChecksWithoutDotNet == 0)
            {
                return Task.FromResult(DotNetCheck.Fine);
            }
            ChecksWithoutDotNet--;
            return Task.FromResult(MissingDotNet);
        }

        public Task<int> ConvertAsync(IReadOnlyList<string> folders, IProgress<WorkProgress>? progress = null, CancellationToken cancellation = default)
        {
            foreach (string mxml in folders.SelectMany(f => Directory.EnumerateFiles(f, "*.MXML", SearchOption.AllDirectories)).ToList())
            {
                File.WriteAllText(mxml[..^".MXML".Length] + ".MBIN", "compiled");
            }
            return Task.FromResult(ExitCode);
        }
    }

    /// <summary>simulates release metadata, downloads and network errors.</summary>
    private sealed class FakeWeb : HttpMessageHandler
    {
        public static readonly byte[] Program = Encoding.UTF8.GetBytes("pretend MBINCompiler");

        private string _json = "";

        public bool Offline { get; set; }

        public List<Uri> Requests { get; } = [];

        public void Release(string version) => _json = $$"""
            {"tag_name": "{{version}}", "assets": [{"name": "libMBIN-dotnet10.dll", "size": {{Program.Length}},
              "digest": "sha256:{{Convert.ToHexStringLower(SHA256.HashData(Program))}}", "browser_download_url": "https://github.com/monkeyman192/MBINCompiler/releases/download/{{version}}/libMBIN-dotnet10.dll"}]}
            """;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request.RequestUri!);
            if (Offline)
            {
                throw new HttpRequestException("No internet (test)");
            }
            HttpContent content = request.RequestUri == MbinCompilerUpdates.LatestRelease ? new StringContent(_json) : new ByteArrayContent(Program);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = content });
        }
    }
}
