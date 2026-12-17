using Plumgen.App.Dialogs;
using Plumgen.App.Shell;
using Plumgen.GameFiles;
using Plumgen.GameFiles.Export;
using Plumgen.GameFiles.MbinCompiler;
using Plumgen.GameFiles.Paks;

namespace Plumgen.App.Export;

/// <summary>
/// checks for compiler and game updates before the first export of a session. refreshes extracted game files when
/// needed.
/// </summary>
internal sealed class GameFilesUpdate(AppFolders folders, SettingsStore settings, IDialogService dialogs, ExportServices services,
    StatusBarViewModel status, IProgress<WorkProgress> progress)
{
    /// <summary>returns false if preparation fails or the user cancels.</summary>
    public async Task<bool> RunAsync()
    {
        bool firstTime = !HasVanillaFiles(folders);
        bool hasMbinCompiler = services.InstalledCompiler(folders, settings.Settings) is not null;
        if (settings.Settings.DisableCompilerUpdateChecks)
        {
            if (!hasMbinCompiler)
            {
                status.ShowError("Export needs MBINCompiler. Choose ‘Check now’ in step 3 to download it.");
                return false;
            }
            return await PrepareVanillaAsync(firstTime, downloaded: false);
        }

        MbinCompilerRelease release;
        try
        {
            status.Show("Checking GitHub for a newer MBINCompiler...");
            release = await services.Updates.LatestAsync();
        }
        catch (Exception e) when (e is HttpRequestException or InvalidDataException or TaskCanceledException)
        {
            Log.Warning("Couldn't check for MBINCompiler updates", e);
            if (!hasMbinCompiler)
            {
                await dialogs.TellAsync("Can't Download MBINCompiler",
                    "PLUMGEN couldn't reach GitHub. Check your connection and try again.");
                status.Show("Export cancelled. MBINCompiler is required.");
                return false;
            }
            if (!await dialogs.ConfirmAsync("Can't Check for MBINCompiler Updates",
                    "Couldn’t check GitHub. Export with the installed version? Recent game updates may require a newer compiler."))
            {
                status.Show("Export cancelled.");
                return false;
            }
            // skipping update checks still allows the initial extraction.
            return !firstTime || await ExtractForTheFirstTimeAsync();
        }

        bool downloaded;
        if (!hasMbinCompiler)
        {
            if (!await DownloadAsync(release, firstDownload: true))
            {
                status.Show("Export cancelled: exporting needs MBINCompiler.");
                return false;
            }
            downloaded = true;
        }
        else
        {
            downloaded = LibMbin.IsNewer(release.Version, services.CurrentVersion(folders, settings.Settings)) && await DownloadAsync(release, firstDownload: false);
        }
        return await PrepareVanillaAsync(firstTime, downloaded);
    }

    public async Task<bool> CheckManuallyAsync()
    {
        MbinCompilerRelease release;
        try
        {
            status.Show("Checking GitHub for MBINCompiler updates...");
            release = await services.Updates.LatestAsync();
        }
        catch (Exception e) when (e is HttpRequestException or InvalidDataException or TaskCanceledException)
        {
            Log.Warning("MBINCompiler check failed", e);
            status.ShowError("Couldn’t check for MBINCompiler updates. Try again later.");
            return false;
        }
        string current = services.CurrentVersion(folders, settings.Settings);
        bool missing = services.InstalledCompiler(folders, settings.Settings) is null;
        if (!missing && !LibMbin.IsNewer(release.Version, current))
        {
            status.Show($"MBINCompiler {current} is up to date.");
            return false;
        }
        return await DownloadAsync(release, missing, manual: true);
    }

    private async Task<bool> PrepareVanillaAsync(bool firstTime, bool downloaded)
    {
        if (firstTime)
        {
            return await ExtractForTheFirstTimeAsync();
        }
        bool gameUpdated = downloaded || await dialogs.ConfirmAsync("Game Updated Since Last Export?",
            "Has No Man's Sky updated since your last export?\n\nChoose Yes to refresh the game files from PCBANKS, " +
            "or No to reuse your local copy.\n\nAfter a game update, mods may need a newer MBINCompiler.");
        if (gameUpdated && await PcbanksFolderAsync() is { } pcbanks)
        {
            await UpdateVanillaFilesAsync(pcbanks);
        }
        return true;
    }

    /// <summary>whether the workspace contains the game files needed for export.</summary>
    public static bool HasVanillaFiles(AppFolders folders) =>
        ModExport.RequiredVanillaFiles.All(file => File.Exists(Path.Combine(folders.VanillaMxmls, file)));

    // extract missing game files before the first export. return false if the user defers extraction.
    private async Task<bool> ExtractForTheFirstTimeAsync()
    {
        await dialogs.TellAsync("PLUMGEN Needs Your Game's Files",
            "Choose GAMEDATA/PCBANKS in your No Man's Sky installation. PLUMGEN reads the biome lists and models " +
            "and saves a local copy. This can take a few minutes the first time.");
        if (await PcbanksFolderAsync() is not { } pcbanks)
        {
            status.Show("Export cancelled: PLUMGEN needs your game's PCBANKS folder to read the vanilla game files.");
            return false;
        }
        await UpdateVanillaFilesAsync(pcbanks);
        return true; // if it failed, the export says which files are missing
    }

    // return true after a successful download. the initial installation is required if no compiler is available.
    private async Task<bool> DownloadAsync(MbinCompilerRelease release, bool firstDownload, bool manual = false)
    {
        bool yes = firstDownload
            ? await dialogs.ConfirmAsync("Download MBINCompiler?",
                $"Export needs MBINCompiler {release.Version} to convert mod files. Download it from github.com/monkeyman192/MBINCompiler?")
            : await dialogs.ConfirmAsync("MBINCompiler Update Available",
                $"Download libMBIN {release.Version} from the MBINCompiler project on GitHub? Your current version is {services.CurrentVersion(folders, settings.Settings)}.");
        if (!yes)
        {
            status.Show("Download cancelled.");
            return false;
        }
        try
        {
            status.Show($"Downloading MBINCompiler {release.Version}...");
            settings.Settings.MbinCompilerSha256 = await services.InstallAsync(release, folders);
        }
        catch (Exception e) when (e is HttpRequestException or InvalidDataException or TaskCanceledException or IOException or UnauthorizedAccessException)
        {
            Log.Error("MBINCompiler download failed", e);
            string message = firstDownload ? "Download failed. Try again later." : "Download failed. Your current compiler is still available.";
            status.ShowError(message);
            await dialogs.TellAsync("MBINCompiler Not Downloaded", message);
            return false;
        }
        settings.Settings.MbinCompilerVersion = release.Version;
        if (!settings.Save())
        {
            status.ShowError("Compiler downloaded. The version could not be saved for next time.");
            return true;
        }
        if (firstDownload || manual)
        {
            status.Show($"Downloaded MBINCompiler {release.Version}.");
            return true;
        }
        await dialogs.TellAsync("MBINCompiler Update",
            $"Downloaded MBINCompiler {release.Version}.\n\nPLUMGEN will refresh the local game files. Leave the app open until the export finishes.");
        return true;
    }

    /// <summary>confirm the saved pcbanks path or prompt for a replacement and save it.</summary>
    public async Task<string?> PcbanksFolderAsync(bool askToKeep = true)
    {
        string saved = settings.Settings.PcbanksFolder;
        if (settings.Settings.HasPcbanksFolder && Directory.Exists(saved) &&
            (!askToKeep || await dialogs.ConfirmAsync("PCBANKS Folder Location",
                $"Use the saved PCBANKS folder?\n\n{saved}\n\nChoose No to select a different folder.")))
        {
            return saved;
        }
        while (await dialogs.PickFolderAsync(@"Select your PCBANKS folder. Looks like: steamapps\common\No Man's Sky\GAMEDATA\PCBANKS") is { } chosen)
        {
            if (chosen.Replace('\\', '/').StartsWith("//", StringComparison.Ordinal))
            {
                await dialogs.TellAsync("Choose a Local Folder", "Select the PCBANKS folder on your computer.");
                continue;
            }
            if (Path.GetFileName(Path.TrimEndingDirectorySeparator(chosen)).Equals("PCBANKS", StringComparison.OrdinalIgnoreCase))
            {
                settings.Settings.PcbanksFolder = chosen;
                settings.Save();
                status.Show("Saved the PCBANKS location for future exports.");
                return chosen;
            }
            await dialogs.TellAsync("Not the PCBANKS Folder", $"That folder isn't called PCBANKS:\n\n{chosen}\n\nIt's in the game's folder: steamapps\\common\\No Man's Sky\\GAMEDATA\\PCBANKS");
        }
        status.Show("No PCBANKS folder chosen.");
        return null;
    }

    private async Task UpdateVanillaFilesAsync(string pcbanks)
    {
        if (services.InstalledCompiler(folders, settings.Settings) is not { } mbinCompiler)
        {
            await dialogs.TellAsync("MBINCompiler Unavailable", "Use Check now in step 3 to download a verified copy. Your existing vanilla files are unchanged.");
            return;
        }
        // recheck runtime requirements after changing compiler versions.
        if ((await DotNetPrompt.EnsureAsync(mbinCompiler, dialogs, status)).DotNetMissing)
        {
            status.Show("Using the previous local copy of the game files.");
            return;
        }
        try
        {
            status.Show("Reading the game's files...");
            VanillaUpdateResult result = await Task.Run(async () =>
                await VanillaGameFiles.UpdateAsync(GamePaks.Read(pcbanks, progress), mbinCompiler, folders, progress));
            string problems = result.Problems.Count > 0 ? "\n\nPlease check:\n" + string.Join("\n", result.Problems) : "";
            status.Show($"Vanilla game files: {result.Decompiled} of {result.Extracted} decompiled.");
            if ((await dialogs.AskAsync(new Question("Vanilla Game Files Extracted",
                    $"{result.Decompiled} of the game's files decompiled to:\n\n{folders.ExtractedVanilla}{problems}",
                    ["OK", "Open PLUMGEN Log"]))).Button == 1)
            {
                dialogs.OpenInSystem(mbinCompiler.LogFile);
            }
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            Log.Error("Updating the vanilla game files failed", e);
            await dialogs.TellAsync("Vanilla Game Files Not Updated", $"{e.Message}\n\nPLUMGEN will use the previous local copy.");
        }
    }
}
