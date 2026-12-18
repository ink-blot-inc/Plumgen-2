using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Plumgen.App.Dialogs;
using Plumgen.App.Shell;
using Plumgen.Core;
using Plumgen.Core.Common;
using Plumgen.Core.Planets;
using Plumgen.GameFiles;
using Plumgen.GameFiles.Export;
using Plumgen.GameFiles.MbinCompiler;
using Plumgen.GameFiles.Paks;

namespace Plumgen.App.Export;

/// <summary>validates export options, tracks progress and exposes the resulting mod folders.</summary>
public sealed partial class ExportViewModel : ViewModelBase
{
    private readonly Project _project;
    private readonly AppFolders _folders;
    private readonly StatusBarViewModel _status;
    private readonly IDialogService _dialogs;
    private readonly SettingsStore _settings;
    internal string SelectedCompiler => _settings.Settings.MbinCompilerVersion;
    private readonly ExportServices _services;
    private readonly PythonRandom _random;
    private readonly Func<DateTime> _now;

    // cache successful preparation for the current session.
    private bool _checkedGameFiles;

    // latest runtime check for the selected compiler.
    private DotNetCheck _dotNet = DotNetCheck.Fine;

    /// <param name="random">shared with the rest of the app (hq trees and grass get random colours).</param>
    /// <param name="now">the time, for the export folder's name (tests give a fixed one).</param>
    public ExportViewModel(Project project, AppFolders folders, StatusBarViewModel status, IDialogService dialogs,
        SettingsStore settings, ExportServices services, PythonRandom random, Func<DateTime>? now = null)
    {
        _project = project;
        _folders = folders;
        _status = status;
        _dialogs = dialogs;
        _settings = settings;
        _services = services;
        _random = random;
        _now = now ?? (() => DateTime.Now);
    }

    public bool CheckCompilerAutomatically
    {
        get => !_settings.Settings.DisableCompilerUpdateChecks;
        set
        {
            if (value == CheckCompilerAutomatically)
            {
                return;
            }
            _settings.Settings.DisableCompilerUpdateChecks = !value;
            OnPropertyChanged();
            if (!_settings.Save())
            {
                _status.ShowError("This setting applies until you close PLUMGEN. Check write access to the data folder.");
            }
        }
    }

    public string CompilerStatus => MbinCompiler() is null
        ? _settings.Settings.MbinCompilerVersion.Length == 0
            ? "MBINCompiler is required for export."
            : "MBINCompiler needs verification. Choose Check now."
        : $"libMBIN {_services.CurrentVersion(_folders, _settings.Settings)}";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ExportCommand), nameof(CheckCompilerCommand), nameof(BackCommand))]
    public partial bool CheckingCompiler { get; private set; }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private async Task CheckCompilerAsync()
    {
        CheckingCompiler = true;
        try
        {
            var update = new GameFilesUpdate(_folders, _settings, _dialogs, _services, _status, new Progress<WorkProgress>());
            if (await update.CheckManuallyAsync())
            {
                _checkedGameFiles = false;
                OnPropertyChanged(nameof(CompilerStatus));
                await CheckDotNetAsync();
            }
        }
        finally
        {
            CheckingCompiler = false;
        }
    }

    // the mod's names and options

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Preview), nameof(NameProblem))]
    public partial string Author { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Preview), nameof(NameProblem))]
    public partial string BiomesName { get; set; } = ExportChecks.DefaultBiomesName;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Preview), nameof(NameProblem))]
    public partial string SpawnerName { get; set; } = ExportChecks.DefaultSpawnerName;

    public string? NameProblem
    {
        get
        {
            string author = Author.Trim();
            return author.Length > 0 && !ExportChecks.IsValidName(author) ? $"The author name {ExportChecks.NameRules}"
                : BiomesName.Length == 0 ? "Please enter a name for the Biomes mod."
                : !ExportChecks.IsValidName(BiomesName) ? $"The Biomes mod name {ExportChecks.NameRules}"
                : SpawnerName.Length == 0 ? "Please enter a name for the Spawner mod."
                : !ExportChecks.IsValidName(SpawnerName) ? $"The Spawner mod name {ExportChecks.NameRules}"
                : null;
        }
    }

    /// <summary>the folders that will be made, e.g. "will create: 'planets_ by me' and 'spawner_ by me'".</summary>
    public string Preview
    {
        get
        {
            string biomes = ExportChecks.WithAuthor(BiomesName, Author.Trim());
            string spawner = ExportChecks.WithAuthor(SpawnerName, Author.Trim());
            // matching names combine both parts in one folder.
            return biomes == spawner ? $"Will create:  '{biomes}'" : $"Will create:  '{biomes}'  and  '{spawner}'";
        }
    }

    /// <summary>'export updated models': the 'models' folder (collisions and fixes for older props).</summary>
    [ObservableProperty]
    public partial bool UpdatedModels { get; set; } = true;

    /// <summary>'export custom hq trees': the 'custommodels' folder (made from the game's files).</summary>
    [ObservableProperty]
    public partial bool CustomHqTrees { get; private set; }

    [RelayCommand]
    private async Task ToggleCustomHqTreesAsync()
    {
        if (CustomHqTrees)
        {
            CustomHqTrees = false;
            return;
        }

        Answer answer = await _dialogs.AskAsync(new Question("Custom HQ tree permissions",
            ExportCredits.TreePrompt, ["I Agree", "No Way!"], RequiresConsent: true));
        CustomHqTrees = answer.Button == 0;
    }

    // while exporting, and after

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ExportCommand), nameof(BackCommand), nameof(CheckCompilerCommand))]
    [NotifyPropertyChangedFor(nameof(ShowResult))]
    public partial bool IsExporting { get; set; }

    partial void OnIsExportingChanged(bool value)
    {
        if (value)
        {
            StepText = "Preparing export…";
            WorkText = "";
            ProgressUnknown = true;
            ProgressValue = 0;
        }
    }

    /// <summary>e.g. "step 3/6: writing sub-biome tile types".</summary>
    [ObservableProperty]
    public partial string StepText { get; set; } = "";

    /// <summary>what's happening in the step, e.g. "writing biomes/my mod/biome 1".</summary>
    [ObservableProperty]
    public partial string WorkText { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ProgressCount))]
    public partial double ProgressValue { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ProgressCount))]
    public partial double ProgressMaximum { get; set; } = 1;

    /// <summary>uses indeterminate progress when the current step has no known total.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ProgressCount))]
    public partial bool ProgressUnknown { get; set; }

    public string ProgressCount => ProgressUnknown ? "" : $"{ProgressValue:0} / {ProgressMaximum:0}";

    /// <summary>the last exported mod's folder, or null.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasResult), nameof(ShowResult))]
    [NotifyCanExecuteChangedFor(nameof(OpenFolderCommand))]
    public partial string? ResultFolder { get; set; }

    // only individual exports have a source folder. a failed compile must never offer install files.
    [ObservableProperty]
    public partial string? SourceFolder { get; private set; }

    [ObservableProperty]
    public partial string? InstallFolder { get; private set; }

    /// <summary>what the last export did.</summary>
    [ObservableProperty]
    public partial string ResultText { get; set; } = "";

    public bool HasResult => ResultFolder is not null;

    public bool ShowResult => HasResult && !IsExporting;

    /// <summary>'◀ back: spawner' was clicked (the main window changes the step).</summary>
    public event Action? BackRequested;

    /// <summary>a checklist link ('go to step 2') was clicked: the step, 1 or 2.</summary>
    public event Action<int>? StepRequested;

    /// <summary>refreshes the export checklist each time the tab opens.</summary>
    public ObservableCollection<ChecklistItem> Checklist { get; } = [];

    /// <summary>shows the checklist for the project as it is now.</summary>
    public void RefreshChecklist()
    {
        Checklist.Clear();
        int biomes = _project.Biomes.Count;
        if (biomes > 0)
        {
            Checklist.Add(new ChecklistItem(IsOk: true, biomes == 1 ? "1 biome to export." : $"{biomes} biomes to export.", null));
        }
        IReadOnlyList<ExportWarning> warnings = ExportChecks.Warnings(_project);
        foreach (ExportWarning warning in warnings)
        {
            Checklist.Add(new ChecklistItem(IsOk: false, warning.Summary, warning.Step) { IsSerious = warning.Serious });
        }
        if (warnings.Count == 0)
        {
            Checklist.Add(new ChecklistItem(IsOk: true, "All biomes have placements. The planet settings are complete.", null));
        }
        if (_dotNet.DotNetMissing)
        {
            Checklist.Add(new ChecklistItem(IsOk: false,
                $"MBINCompiler requires Microsoft’s {_dotNet.RuntimeName}. Install it before exporting. You can leave PLUMGEN open.",
                null, _dotNet.DownloadPage));
        }
    }

    /// <summary>check installed runtimes without starting an external program at app startup.</summary>
    public async Task<DotNetCheck> CheckDotNetAsync(Func<DotNetCheck>? findInstalled = null)
    {
        _dotNet = await Task.Run(findInstalled ?? (() => DotNetCheck.Fine));
        RefreshChecklist();
        return _dotNet;
    }

    [RelayCommand]
    private void OpenLink(string url) => _dialogs.OpenInSystem(url);

    [RelayCommand]
    private void GoToStep(int step) => StepRequested?.Invoke(step);

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private void Back() => BackRequested?.Invoke();

    private bool IsIdle() => !IsExporting && !CheckingCompiler;

    [RelayCommand(CanExecute = nameof(HasResult))]
    private void OpenFolder() => OpenResultDirectory(ResultFolder);

    [RelayCommand]
    private void OpenSource() => OpenResultDirectory(SourceFolder);

    [RelayCommand]
    private void OpenInstall() => OpenResultDirectory(InstallFolder);

    private void OpenResultDirectory(string? path)
    {
        if (path is null)
        {
            return;
        }
        if (!Directory.Exists(path))
        {
            _status.ShowError("Can’t find this folder. Check whether the export was moved or renamed.");
            return;
        }
        _dialogs.OpenInSystem(path);
    }

    // exporting

    /// <summary>validates the project and runs the export. returns false on cancellation or failure.</summary>
    [RelayCommand(CanExecute = nameof(IsIdle))]
    public async Task<bool> ExportAsync()
    {
        IsExporting = true;
        try
        {
            if (await CheckNamesAsync() is not { } options || !await ConfirmWarningsAsync(options) || !await PrepareAsync())
            {
                return false;
            }
            return await RunExportAsync(options);
        }
        finally
        {
            IsExporting = false;
        }
    }

    // prepare game files once per session. verify the selected compiler and its runtime before each export.
    private async Task<bool> PrepareAsync()
    {
        if (!_checkedGameFiles)
        {
            StepText = "Before exporting: MBINCompiler and the game's files";
            var progress = new Progress<WorkProgress>(work => ShowProgress(StepText, work));
            bool ready = await new GameFilesUpdate(_folders, _settings, _dialogs, _services, _status, progress).RunAsync();
            OnPropertyChanged(nameof(CompilerStatus));
            if (!ready)
            {
                return false; // the status bar shows the reason.
            }
            _checkedGameFiles = true;
        }
        if (MbinCompiler() is not { } mbinCompiler)
        {
            _checkedGameFiles = false; // retry preparation on the next export.
            _status.ShowError("Export needs a verified MBINCompiler. Choose Check now in step 3.");
            return false;
        }
        _dotNet = await DotNetPrompt.EnsureAsync(mbinCompiler, _dialogs, _status);
        RefreshChecklist();
        return !_dotNet.DotNetMissing;
    }

    // validate the output names before building export options. return null after reporting a naming error.
    private async Task<ModExportOptions?> CheckNamesAsync()
    {
        if (NameProblem is { } problem)
        {
            await _dialogs.TellAsync("Invalid Name", problem);
            return null;
        }
        return OptionsFor(label: "");
    }

    // insert the batch label before the optional author suffix.
    private ModExportOptions OptionsFor(string label) =>
        new(ExportChecks.WithAuthor(BiomesName + label, Author.Trim()), ExportChecks.WithAuthor(SpawnerName + label, Author.Trim()), UpdatedModels, CustomHqTrees);

    // confirm nonfatal export warnings. return false if the user declines.
    private async Task<bool> ConfirmWarningsAsync(ModExportOptions options)
    {
        foreach (ExportWarning warning in ExportChecks.Warnings(_project))
        {
            if (!await _dialogs.ConfirmAsync(warning.Title, warning.Message))
            {
                _status.Show("Export cancelled.");
                return false;
            }
        }
        IReadOnlyList<string> usingTrees = options.CustomHqTrees ? [] : ExportChecks.BiomesUsingCustomHqTrees(_project.Biomes);
        if (usingTrees.Count > 0)
        {
            string names = string.Join("\n", usingTrees.Take(10)) + (usingTrees.Count > 10 ? $"\n...and {usingTrees.Count - 10} more" : "");
            if (!await _dialogs.ConfirmAsync("Custom HQ Trees Not Exported",
                    $"These biomes use custom HQ trees (the 'CUSTOMMODELS' folder), but 'Export custom HQ trees' isn't ticked:\n\n{names}\n\n" +
                    "In game, these trees only show up if CUSTOMMODELS is installed some other way (e.g. the Custom Models pack). To " +
                    "include them in this mod, click 'No' and tick 'Export custom HQ trees'.\n\nExport anyway?"))
            {
                _status.Show("Export cancelled.");
                return false;
            }
        }
        return true;
    }

    private async Task<bool> RunExportAsync(ModExportOptions options)
    {
        var export = new ModExport(_folders, MbinCompiler(), _random);
        if (!await HasVanillaFilesAsync(export))
        {
            return false;
        }
        IReadOnlyDictionary<SubBiome, string> sources = await CustomSubBiomeSourcesAsync(_project, null, new SubBiomeAnswer());
        string? pcbanks = options.CustomHqTrees ? await PcbanksFolderAsync() : null;

        ExportedModFolders? folders = null;
        var progress = new Progress<ExportProgress>(p => ShowProgress(p.Step, p.Work));
        try
        {
            folders = new ExportedModFolders(_folders.ExportedMods, _now(), options);
            _status.Show("Exporting your mod…");
            // write the export files off the ui thread.
            ModExportResult result = await Task.Run(() => export.RunAsync(_project, options, folders, sources, pcbanks, progress));
            await ShowResultAsync(result, options);
            return result.Compiled;
        }
        catch (Exception e) when (IsExportError(e))
        {
            Log.Error("Export failed", e);
            _status.Show("Export failed. Check plumgen.log for details.");
            string location = folders is null ? "" : $"\n\nThe files written so far are in:\n{folders.Root}";
            await _dialogs.TellAsync("Export Failed",
                $"{e.Message}{location}\n\nSee plumgen.log in Folders & About for details. Review it for private information before sharing.");
            return false;
        }
    }

    // report file access and game data errors to the user.
    private static bool IsExportError(Exception e) =>
        e is IOException or InvalidDataException or System.ComponentModel.Win32Exception or System.Xml.XmlException or UnauthorizedAccessException or GameFilesException;

    // check for missing vanilla files before writing the mod.
    private async Task<bool> HasVanillaFilesAsync(ModExport export)
    {
        if (export.MissingVanillaFiles() is not { Count: > 0 } missing)
        {
            return true;
        }
        await _dialogs.TellAsync("Vanilla Game Files Missing",
            $"The export starts from the game's own files, but these are missing from '{_folders.VanillaMxmls}':\n\n{string.Join("\n", missing)}\n\n" +
            "PLUMGEN reads them from your game: export again and choose your game's PCBANKS folder when asked (or answer 'Yes' " +
            "to 'Game Updated Since Last Export?').");
        _checkedGameFiles = false;
        return false;
    }

    // resolve pcbanks for custom hq trees. prompt if the saved location is missing.
    private Task<string?> PcbanksFolderAsync() =>
        new GameFilesUpdate(_folders, _settings, _dialogs, _services, _status, new Progress<WorkProgress>()).PcbanksFolderAsync(askToKeep: false);

    // 'advanced: bulk import & update'

    /// <summary>
    /// exports each entry in <paramref name="modFolders"/> separately. the batch shares export options and prompts.
    /// report skipped mods from <paramref name="prepare"/> alongside completed exports.
    /// </summary>
    public async Task UpdateSeveralModsAsync(IReadOnlyList<string> modFolders, Func<string, ModToUpdate> prepare)
    {
        IsExporting = true;
        try
        {
            if (await CheckNamesAsync() is not { } options || !await PrepareAsync())
            {
                return;
            }
            var export = new ModExport(_folders, MbinCompiler(), _random);
            if (!await HasVanillaFilesAsync(export))
            {
                return;
            }
            string? pcbanks = options.CustomHqTrees ? await PcbanksFolderAsync() : null;

            var answer = new SubBiomeAnswer(); // reuse this choice for the entire batch.
            var lines = new List<string>();
            int exported = 0;
            for (int i = 0; i < modFolders.Count; i++)
            {
                string modFolder = modFolders[i];
                string mod = $"Mod {i + 1} of {modFolders.Count} ('{modFolder}')";
                ShowProgress($"{mod}: importing and fixing", new WorkProgress(0, 0, "Reading its biome files..."));
                ModToUpdate prepared;
                try
                {
                    prepared = await Task.Run(() => prepare(modFolder));
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException or FormatException)
                {
                    Log.Error($"Importing '{modFolder}' failed.", e);
                    lines.Add($"✗ {modFolder}: not imported: {e.Message}");
                    continue;
                }
                if (prepared.Project is not { } project)
                {
                    lines.Add($"✗ {modFolder}: not exported: {prepared.Skipped}");
                    continue;
                }

                ModExportOptions modOptions = OptionsFor(ExportChecks.NamePart(modFolder));
                IReadOnlyDictionary<SubBiome, string> sources =
                    await CustomSubBiomeSourcesAsync(project, Path.Combine(_folders.BiomesToImport, modFolder), answer);
                ExportedModFolders? folders = null;
                var progress = new Progress<ExportProgress>(p => ShowProgress($"{mod}: {p.Step}", p.Work));
                try
                {
                    folders = new ExportedModFolders(_folders.ExportedMods, _now(), modOptions, ExportChecks.NamePart(modFolder));
                    ModExportResult result = await Task.Run(() => export.RunAsync(project, modOptions, folders, sources, pcbanks, progress));
                    if (result.Compiled)
                    {
                        exported++;
                    }
                    IEnumerable<string> notes = prepared.Notes.Concat(result.Problems);
                    if (!options.CustomHqTrees && ExportChecks.BiomesUsingCustomHqTrees(project.Biomes).Count > 0)
                    {
                        notes = notes.Append("some biomes use custom HQ trees, which weren't exported ('Export custom HQ trees' isn't ticked)");
                    }
                    lines.Add((result.Compiled ? "✓" : "⚠") + $" {modFolder}: '{modOptions.BiomesName}' and '{modOptions.SpawnerName}'" +
                        (result.Compiled ? "" : ", NOT compiled") + $", in '{Path.GetFileName(folders.Root)}'" +
                        string.Concat(notes.Select(note => $"\n      • {note}")));
                }
                catch (Exception e) when (IsExportError(e))
                {
                    Log.Error($"Exporting '{modFolder}' failed", e);
                    string location = folders is null ? "" : $" (the files written so far are in '{Path.GetFileName(folders.Root)}')";
                    lines.Add($"✗ {modFolder}: export failed: {e.Message}{location}");
                }
            }
            await ShowSeveralResultAsync(exported, modFolders.Count, lines);
        }
        finally
        {
            IsExporting = false;
        }
    }

    private async Task ShowSeveralResultAsync(int exported, int count, IReadOnlyList<string> lines)
    {
        SourceFolder = null;
        InstallFolder = null;
        ResultFolder = _folders.ExportedMods;
        StepText = "";
        WorkText = "";
        ProgressUnknown = false;
        ProgressValue = ProgressMaximum;
        string summary = $"Updated {exported} of {count} mods.\n\n{string.Join("\n", lines)}";
        string instructions = exported == 0 ? "Check the messages above before trying again."
            : $"For each successful export, copy the folders inside '{ExportedModFolders.ModsFolderName}' to GAMEDATA/MODS.";
        ResultText = $"{summary}\n\n{instructions}";
        string title = exported == 0 ? "No Mods Updated" : exported == count ? "Mods Updated!" : "Mods Updated, Some Not";
        _status.Show($"Updated {exported} of {count} mods. See the export summary.");
        Answer answer = await _dialogs.AskAsync(new Question(title, ResultText, ["Open Folder", "OK"]));
        if (answer.Button == 0)
        {
            _dialogs.OpenInSystem(_folders.ExportedMods);
        }
    }

    // resolve the active compiler. export reports a missing installation.
    private IMbinCompiler? MbinCompiler()
    {
        return _services.InstalledCompiler(_folders, _settings.Settings);
    }

    // ask once per export, including batches, whether the imported sub-biome files are current.
    private sealed class SubBiomeAnswer
    {
        public bool? UpToDate { get; set; }
    }

    /// <summary>uses imported sub-biome files when current, otherwise prompts for vanilla replacements.</summary>
    /// <param name="modFolder">source folder for a single mod, or null to search all imported roots.</param>
    private async Task<IReadOnlyDictionary<SubBiome, string>> CustomSubBiomeSourcesAsync(Project project, string? modFolder, SubBiomeAnswer answer)
    {
        var sources = new Dictionary<SubBiome, string>();
        foreach (SubBiome subBiome in project.Spawner.SubBiomes.Where(subBiome => !SpawnerExport.IsVanilla(subBiome)))
        {
            if (!subBiome.RequiresVanillaTemplate)
            {
                string? imported = subBiome.ImportedXml is null ? ImportedFileOf(subBiome, modFolder) : subBiome.Filename;
                if (imported is null)
                {
                    continue; // the export reports it
                }
                answer.UpToDate ??= await _dialogs.ConfirmAsync("Custom Sub-Biome File Found",
                    $"Your mod uses custom sub-biome files for weather, colours and terrain. One example is {SpawnerEdits.DisplayPath(subBiome.Filename)}.\n\n" +
                    "Are these files up to date with the current game?\n\nYes = export them as they are.\nNo = for each one, you'll pick a " +
                    "vanilla sub-biome to use instead.");
                if (answer.UpToDate.Value)
                {
                    sources[subBiome] = imported;
                    continue;
                }
            }
            string[] vanilla = Directory.EnumerateFiles(Path.Combine(_folders.VanillaMxmls, "metadata", "simulation", "solarsystem", "BIOMES"), "*biome.MXML", SearchOption.AllDirectories)
                .Select(file => Path.GetRelativePath(_folders.VanillaMxmls, file).Replace('\\', '/'))
                .Order(StringComparer.Ordinal)
                .ToArray();
            IReadOnlyList<string> picked = await _dialogs.PickAsync(new PickQuestion("Pick a Vanilla Sub-Biome",
                $"Pick the vanilla sub-biome to use in place of this outdated custom one:\n\n{SpawnerEdits.DisplayPath(subBiome.Filename)}\n\n" +
                "It decides the weather, colour palette, screen filter, ground textures, etc.", vanilla, "Use It"));
            if (picked.Count > 0)
            {
                sources[subBiome] = Path.Combine(_folders.VanillaMxmls, picked[0]);
            }
        }
        return sources;
    }

    // resolve imported sub-biomes case-insensitively. in bulk mode, map the normalized biomes prefix back to the
    // original mod folder.
    private string? ImportedFileOf(SubBiome subBiome, string? modFolder)
    {
        const string ImportFolderName = "_BIOMES Xmls Folder Goes Here";
        int at = subBiome.Filename.LastIndexOf(ImportFolderName, StringComparison.Ordinal);
        string folder = modFolder ?? _folders.BiomesToImport;
        if (at < 0 || !Directory.Exists(folder))
        {
            return null;
        }
        string wanted = subBiome.Filename[(at + ImportFolderName.Length)..].Replace('\\', '/').Trim('/');
        if (modFolder is not null)
        {
            wanted = wanted[(wanted.IndexOf('/') + 1)..];
        }
        return Directory.EnumerateFiles(folder, "*", new EnumerationOptions
        {
            RecurseSubdirectories = true,
            IgnoreInaccessible = false,
            AttributesToSkip = FileAttributes.ReparsePoint,
        })
            .FirstOrDefault(file => Path.GetRelativePath(folder, file).Replace('\\', '/').Equals(wanted, StringComparison.OrdinalIgnoreCase));
    }

    private void ShowProgress(string step, WorkProgress work)
    {
        StepText = step;
        WorkText = work.Message;
        ProgressUnknown = work.Total == 0;
        ProgressMaximum = Math.Max(work.Total, 1);
        ProgressValue = work.Current;
    }

    private async Task ShowResultAsync(ModExportResult result, ModExportOptions options)
    {
        SourceFolder = result.Folders.Mxmls;
        InstallFolder = result.Compiled ? result.Folders.Mods : null;
        ResultFolder = result.Folders.Root;
        string problems = result.Problems.Count > 0 ? "\n\nPlease check:\n• " + string.Join("\n• ", result.Problems) : "";
        StepText = "";
        WorkText = "";
        ProgressUnknown = false;
        ProgressValue = ProgressMaximum;
        if (!result.Compiled)
        {
            ResultText = $"Compilation failed. Your work is in Source Files. Fix the issue below and export again.{problems}";
            _status.ShowError("Compilation failed. Open Source Files to see your work.");
            await _dialogs.TellAsync("Mod Not Compiled", ResultText);
            return;
        }
        ResultText = $"Saved to: {result.Folders.Root}\n\nCopy the folders inside '{ExportedModFolders.ModsFolderName}' to your game's GAMEDATA/MODS folder.{problems}";
        _status.Show($"Export finished: '{options.BiomesName}' and '{options.SpawnerName}' are in '{Path.GetFileName(_folders.ExportedMods)}'.");
        Answer answer = await _dialogs.AskAsync(new Question("New Mod Saved!",
            $"Saved to:\n\n{result.Folders.Root}\n\nCopy the folders inside '{ExportedModFolders.ModsFolderName}' " +
            $"to your game's GAMEDATA/MODS folder.{problems}", ["Open Ready to Install", "OK"]));
        if (answer.Button == 0)
        {
            OpenInstall();
        }
    }
}

/// <summary>
/// import and repair results for one mod. a null <paramref name="Project"/> indicates a skipped export, with the
/// reason in <paramref name="Skipped"/>.
/// </summary>
public sealed record ModToUpdate(Project? Project, string? Skipped, IReadOnlyList<string> Notes);

/// <summary>export checklist entry with an optional editor step or help link for resolving the issue.</summary>
public sealed record ChecklistItem(bool IsOk, string Text, int? Step, string? Url = null)
{
    /// <summary>crash risk or missing required data. batch updates skip the affected mod.</summary>
    public bool IsSerious { get; init; }

    /// <summary>nonfatal export warning.</summary>
    public bool IsWarning => !IsOk && !IsSerious;

    public string Mark => IsOk ? "✓" : "⚠";

    public bool HasStep => Step is not null;

    public string StepLink => $"Go to step {Step}";

    public bool HasUrl => Url is not null;
}
