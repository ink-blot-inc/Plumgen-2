using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Plumgen.App.About;
using Plumgen.App.BuildBiomes;
using Plumgen.App.Dialogs;
using Plumgen.App.Export;
using Plumgen.App.PlaceOnPlanets;
using Plumgen.Core;
using Plumgen.GameFiles;
using Plumgen.GameFiles.MbinCompiler;

namespace Plumgen.App.Shell;

/// <summary>
/// the main window: the 3 steps (one tab each) and the status bar.
/// </summary>
public sealed partial class MainWindowViewModel : ViewModelBase
{
    /// <param name="project">project shared by all three tabs.</param>
    /// <param name="folders">workspace and application paths.</param>
    /// <param name="dialogs">modal prompts owned by this window.</param>
    /// <param name="settings">optional settings store for persistent preferences.</param>
    /// <param name="exportServices">compiler and update services. defaults to production services.</param>
    public MainWindowViewModel(Project project, AppFolders folders, StatusBarViewModel status, IDialogService dialogs,
        SettingsStore? settings = null, ExportServices? exportServices = null)
    {
        settings ??= SettingsStore.InMemory();
        _project = project;
        Status = status;
        BuildBiomes = new BuildBiomesViewModel(project, folders, status, dialogs, settings);
        PlaceOnPlanets = new PlaceOnPlanetsViewModel(project, status, dialogs);
        Export = new ExportViewModel(project, folders, status, dialogs, settings, exportServices ?? ExportServices.Real(), BuildBiomes.Random);
        Export.BackRequested += () => SelectedStepIndex = 1;
        Export.StepRequested += step => SelectedStepIndex = step - 1;
        _about = () => new AboutViewModel(folders, dialogs, settings);
        _dialogs = dialogs;
        // next can validate on the current page before selecting any other tab.
        BuildBiomes.NextRequested += () => LeaveStep1Async(1);
        var severalMods = new SeveralModsUpdate(folders, status, dialogs, Export, () => BuildBiomes.Validation.Settings, BuildBiomes.Random, () => GoTo(2));
        BuildBiomes.UpdateSeveralModsRequested += severalMods.RunAsync;
        PlaceOnPlanets.StepRequested += direction => SelectedStepIndex = 1 + direction;
        if (!Status.IsError)
        {
            Status.Show(Welcome);
        }
    }

    private const string Welcome = "Welcome to PLUMGEN! Start in step 1: build your biomes.";

    /// <summary>refresh the export checklist with any reported runtime requirement.</summary>
    public async Task CheckDotNetAsync(Func<DotNetCheck>? findInstalled = null)
    {
        DotNetCheck check = await Export.CheckDotNetAsync(findInstalled);
        if (check.DotNetMissing && Status.Message == Welcome)
        {
            Status.Show($"{Welcome} Export requires the {check.RuntimeName}. See step 3 for installation details.");
        }
    }

    private readonly Project _project;
    private readonly Func<AboutViewModel> _about;
    private readonly IDialogService _dialogs;

    /// <summary>confirms closing when the project contains unsaved work or an export is in progress.</summary>
    public async Task<bool> ConfirmQuitAsync()
    {
        if (Export.IsExporting)
        {
            return await _dialogs.ConfirmAsync("Quit While Exporting?",
                "Your mod is still exporting. If you quit now, some files may be incomplete.\n\nQuit anyway?", "Quit", "Keep Exporting");
        }
        if (_project.Biomes.Count == 0)
        {
            return true; // no biomes to save.
        }
        return await _dialogs.ConfirmAsync("Quit PLUMGEN?",
            "Any unsaved changes will be lost. Saved presets and previous exports are unaffected.\n\nQuit PLUMGEN?", "Quit", "Cancel");
    }

    /// <summary>the quick start guide: f1, or 'quick start' in the status bar.</summary>
    [RelayCommand]
    private Task QuickStartAsync() => _dialogs.ShowQuickStartAsync();

    /// <summary>'about' (in the status bar).</summary>
    [RelayCommand]
    private Task AboutAsync() => _dialogs.ShowAboutAsync(_about());

    public string Title { get; } = $"PLUMGEN {AppInfo.Version}";

    public StatusBarViewModel Status { get; }

    public BuildBiomesViewModel BuildBiomes { get; }

    public PlaceOnPlanetsViewModel PlaceOnPlanets { get; }

    public ExportViewModel Export { get; }

    /// <summary>which tab is open: 0 = build biomes, 1 = spawner, 2 = export mod.</summary>
    [ObservableProperty]
    public partial int SelectedStepIndex { get; set; }

    // skip duplicate checks during programmatic navigation.
    private bool _changingStep;

    // direct tab selection (including keyboard navigation) also needs the checks from next.
    partial void OnSelectedStepIndexChanged(int oldValue, int newValue)
    {
        if (_changingStep)
        {
            return;
        }
        if (Export.IsExporting)
        {
            // keep biomes and planet settings stable throughout export.
            Dispatcher.UIThread.Post(() => GoTo(2, announce: false));
            Status.Show("Please wait for the export to finish.");
            return;
        }
        if (oldValue == 0 && newValue > 0)
        {
            // ignore navigation attempted during an import, even if it finishes before the callback runs.
            bool importing = BuildBiomes.IsImporting;
            // wait for the tab change to finish. the control ignores reentrant selection changes.
            Dispatcher.UIThread.Post(async () =>
            {
                GoTo(0, announce: false);
                if (!importing)
                {
                    await LeaveStep1Async(newValue);
                }
            }, DispatcherPriority.Send);
            return;
        }
        Announce(newValue);
    }

    private async Task LeaveStep1Async(int step)
    {
        if (BuildBiomes.IsImporting || Export.IsExporting)
        {
            return;
        }
        string? message = Status.Message;
        if (!await BuildBiomes.Validation.BeforeStep2Async() || !await PlaceOnPlanets.FillMissingAsync())
        {
            return;
        }
        PlaceOnPlanets.ClearHistory(); // start a separate spawner undo history on each visit.
        GoTo(step, announce: Status.Message == message); // preserve any validation message.
    }

    private void GoTo(int step, bool announce = true)
    {
        _changingStep = true;
        SelectedStepIndex = step;
        _changingStep = false;
        if (announce)
        {
            Announce(step);
        }
        else if (step == 1)
        {
            PlaceOnPlanets.Show();
        }
        else if (step == 2)
        {
            Export.RefreshChecklist();
        }
    }

    private void Announce(int step)
    {
        switch (step)
        {
            case 0:
                Status.Show("Step 1 of 3: Build Biomes.");
                break;
            case 1:
                PlaceOnPlanets.Show(); // reload edits from build biomes.
                Status.Show(_project.Biomes.Count == 0
                    ? "Step 2 of 3: Spawner. Go back to step 1 to add a biome first."
                    : "Step 2 of 3: Spawner. Choose where your biomes appear, then go to Export Mod.");
                break;
            case 2:
                Export.RefreshChecklist(); // refresh the export checks for the current project.
                Status.Show("Review the checklist and folder names before exporting.");
                break;
        }
    }

    // dispatch shortcuts only to the active tab. each editor owns its undo and redo history.

    [RelayCommand]
    private void Undo() => Run(SelectedStepIndex switch { 0 => BuildBiomes.UndoCommand, 1 => PlaceOnPlanets.UndoCommand, _ => null });

    [RelayCommand]
    private void Redo() => Run(SelectedStepIndex switch { 0 => BuildBiomes.RedoCommand, 1 => PlaceOnPlanets.RedoCommand, _ => null });

    // ctrl+a in step 2: select all of 'your biomes'
    [RelayCommand]
    private void SelectAll() => Run(SelectedStepIndex == 1 ? PlaceOnPlanets.SelectAllCommand : null);

    private static void Run(System.Windows.Input.ICommand? command)
    {
        if (command?.CanExecute(null) == true)
        {
            command.Execute(null);
        }
    }

    [RelayCommand]
    private void Import() => InStep1(BuildBiomes.ImportCommand);

    [RelayCommand]
    private void DuplicateBiome() => InStep1(BuildBiomes.Biomes.DuplicateCommand);

    [RelayCommand]
    private void RenameBiome() => InStep1(BuildBiomes.Biomes.StartRenameCommand);

    [RelayCommand]
    private void Search() => InStep1(BuildBiomes.Biomes.StartSearchCommand);

    [RelayCommand]
    private void BulkEdit() => InStep1(BuildBiomes.Bulk.ApplyCommand);

    private void InStep1(System.Windows.Input.ICommand command)
    {
        if (SelectedStepIndex == 0 && command.CanExecute(null))
        {
            command.Execute(null);
        }
    }
}
