using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Plumgen.App.Dialogs;
using Plumgen.App.Shell;
using Plumgen.GameFiles;
using Plumgen.GameFiles.Settings;

namespace Plumgen.App.About;

/// <summary>
/// provides version details, workspace shortcuts, migration tools and third-party notices for folders &amp; about.
/// </summary>
public sealed partial class AboutViewModel : ViewModelBase
{
    public const string Website = "https://github.com/ink-blot-inc/Plumgen-2";

    private readonly AppFolders _folders;
    private readonly IDialogService _dialogs;
    private readonly SettingsStore _settings;

    public AboutViewModel(AppFolders folders, IDialogService dialogs, SettingsStore settings)
    {
        _folders = folders;
        _dialogs = dialogs;
        _settings = settings;
    }

    public string Title { get; } = $"PLUMGEN {AppInfo.Version}";

    public string Author { get; } = "Author: ink-blot-inc";

    /// <summary>affiliation and warranty disclaimer.</summary>
    public string Disclaimer { get; } =
        "PLUMGEN is an unofficial, fan-made tool. It is not affiliated with, endorsed, sponsored or approved by Hello Games " +
        "Ltd. No Man's Sky and Hello Games are trademarks of their respective owners, and are named here only to say what " +
        "PLUMGEN works with. PLUMGEN is provided \"as is\", without warranty of any kind: mods made with it are used at your " +
        "own risk. Back up your saves before trying new mods.";

    public string UserFilesFolder => _folders.UserFiles;

    public string AppDataFolder => _folders.AppData;

    /// <summary>third-party license notices embedded in the app.</summary>
    public string Notices { get; } = ReadNotices();

    /// <summary>result of the last migration from an earlier plumgen installation.</summary>
    [ObservableProperty]
    public partial string Message { get; private set; } = "";

    [RelayCommand]
    private void OpenUserFiles() => _dialogs.OpenInSystem(_folders.UserFiles);

    [RelayCommand]
    private void OpenAppData() => _dialogs.OpenInSystem(_folders.AppData);

    [RelayCommand]
    private void OpenWebsite() => _dialogs.OpenInSystem(Website);

    [RelayCommand]
    private void OpenFolder(string name)
    {
        string path = name switch
        {
            "Imports" => _folders.BiomesToImport,
            "Exports" => _folders.ExportedMods,
            "Templates" => _folders.BiomeTemplates,
            "Presets" => _folders.Presets,
            "Biomes" => _folders.VanillaBiomes,
            "Models" => _folders.VanillaModels,
            _ => throw new ArgumentOutOfRangeException(nameof(name)),
        };
        if (!Directory.Exists(path))
        {
            Message = name is "Biomes" or "Models"
                ? "Vanilla files are extracted from your game on the first export."
                : $"Folder missing: {path}";
            return;
        }
        Message = "";
        _dialogs.OpenInSystem(path);
    }

    /// <summary>copies presets, biome templates and the saved pcbanks path from an older installation.</summary>
    [RelayCommand]
    private async Task CopyFromOldPlumgenAsync()
    {
        string? folder = await _dialogs.PickFolderAsync("Choose your previous PLUMGEN workspace or the folder containing _Presets");
        if (folder is null)
        {
            return;
        }
        if (!OldPlumgenFiles.IsPlumgenFolder(folder))
        {
            Message = $"No presets or templates folder found in:\n{folder}";
            return;
        }
        try
        {
            OldPlumgenCopy copy = OldPlumgenFiles.Copy(folder, _folders, _settings.Settings);
            if (copy.PcbanksFolder is not null)
            {
                _settings.Save();
            }
            Message = $"Copied {copy.Presets} presets and {copy.Templates} biome templates. No existing files were overwritten." +
                      (copy.PcbanksFolder is not null ? $"\nThe game's PCBANKS folder: {copy.PcbanksFolder}" : "");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Log.Error($"Copying from {folder} failed", e);
            Message = $"Copying failed: {e.Message}";
        }
    }

    private static string ReadNotices()
    {
        using Stream? stream = typeof(AboutViewModel).Assembly.GetManifestResourceStream("THIRD-PARTY-NOTICES.txt");
        if (stream is null)
        {
            return "See App/THIRD-PARTY-NOTICES.txt in the PLUMGEN installation folder.";
        }
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return reader.ReadToEnd();
    }
}
