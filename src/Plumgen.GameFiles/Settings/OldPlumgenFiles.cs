namespace Plumgen.GameFiles.Settings;

/// <summary>migration counts for an existing installation.</summary>
/// <param name="Presets">preset files copied.</param>
/// <param name="Templates">biome template files copied.</param>
/// <param name="PcbanksFolder">the game's pcbanks folder it had saved (now saved here too), or null.</param>
public sealed record OldPlumgenCopy(int Presets, int Templates, string? PcbanksFolder);

/// <summary>locates presets, templates and the saved game path in earlier workspace layouts.</summary>
public static class OldPlumgenFiles
{
    /// <summary>checks for presets or templates in a previous workspace.</summary>
    public static bool IsPlumgenFolder(string folder) =>
        Directory.Exists(new AppFolders(folder).Presets) || Directory.Exists(new AppFolders(folder).BiomeTemplates);

    /// <summary>
    /// copies missing presets and templates. import the saved pcbanks location only if the current workspace has none.
    /// </summary>
    public static OldPlumgenCopy Copy(string oldFolder, AppFolders folders, UserSettings settings)
    {
        var previous = new AppFolders(oldFolder);
        int presets = CopyNew(previous.Presets, folders.Presets, ".json");
        int templates = CopyNew(previous.BiomeTemplates, folders.BiomeTemplates, ".csv", ".txt");

        string? pcbanks = null;
        foreach (string file in new[] { Path.Combine(oldFolder, "AppData", "user_settings.json"), Path.Combine(oldFolder, "Resources", "user_settings.json"), previous.SettingsFile })
        {
            if (File.Exists(file) && UserSettings.Load(file) is { HasPcbanksFolder: true } old && Directory.Exists(old.PcbanksFolder))
            {
                pcbanks = old.PcbanksFolder;
                break;
            }
        }
        if (pcbanks is not null && !settings.HasPcbanksFolder)
        {
            settings.PcbanksFolder = pcbanks;
        }
        Log.Info($"Copied from {oldFolder}: {presets} presets, {templates} templates, PCBANKS folder: {pcbanks ?? "none"}");
        return new OldPlumgenCopy(presets, templates, pcbanks);
    }

    // only the kinds of files these folders hold (anything else, e.g. a program someone put there, isn't copied)
    private static int CopyNew(string from, string to, params string[] extensions)
    {
        if (!Directory.Exists(from) || Path.GetFullPath(from) == Path.GetFullPath(to))
        {
            return 0;
        }
        Directory.CreateDirectory(to);
        int copied = 0;
        foreach (string file in Directory.EnumerateFiles(from).Where(file => extensions.Contains(Path.GetExtension(file).ToLowerInvariant())))
        {
            string target = Path.Combine(to, Path.GetFileName(file));
            if (!File.Exists(target))
            {
                File.Copy(file, target);
                copied++;
            }
        }
        return copied;
    }
}
