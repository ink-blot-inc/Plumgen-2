using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Plumgen.App.Dialogs;
using Plumgen.App.Shell;
using Plumgen.GameFiles;
using Plumgen.GameFiles.Import;
using Plumgen.GameFiles.Templates;

namespace Plumgen.App.BuildBiomes;

/// <summary>builds a csv template from the props in imported biomes.</summary>
public sealed partial class MakeTemplateViewModel : ViewModelBase
{
    private readonly SettingsStore? _settings;
    private readonly AppFolders _folders;
    private readonly StatusBarViewModel _status;
    private readonly IDialogService _dialogs;
    private readonly TemplateChoiceViewModel _template;

    public MakeTemplateViewModel(AppFolders folders, StatusBarViewModel status, IDialogService dialogs, TemplateChoiceViewModel template, SettingsStore? settings = null)
    {
        _settings = settings;
        _folders = folders;
        _status = status;
        _dialogs = dialogs;
        _template = template;
    }

    /// <summary>disables template creation while a job is running.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(MakeCommand))]
    public partial bool IsMaking { get; private set; }

    private bool CanMake => !IsMaking;

    [RelayCommand(CanExecute = nameof(CanMake))]
    private async Task MakeAsync()
    {
        string folder = _folders.BiomesToImport;
        if (await ImportFolderChecks.ChooseAsync(folder, _dialogs, _status, "turn into a template") is not { } plan)
        {
            return;
        }
        if (await _dialogs.AskGameVersionAsync() is not { } version)
        {
            _status.Show("No template made.");
            return;
        }
        string? name = await AskNameAsync(version);
        if (name is null)
        {
            _status.Show("No template made.");
            return;
        }
        string csv = Path.Combine(_folders.BiomeTemplates, BiomeTemplateMaker.FileName(name));
        if (File.Exists(csv) && !await _dialogs.ConfirmAsync("Replace Template?",
                $"There's already a biome template (csv) called '{Path.GetFileName(csv)}'. Replace it?"))
        {
            _status.Show("No template made.");
            return;
        }

        IsMaking = true;
        var progress = new Progress<WorkProgress>(p => _status.Show($"Making the biome template (csv), {p.Current}/{p.Total}: {p.Message}"));
        try
        {
            Log.Info($"Making the biome template (csv) '{csv}' from '{folder}' ({version}).");
            // process files off the ui thread.
            using var source = await ImportFolderChecks.PrepareAsync(plan, _settings?.Settings.MbinCompilerVersion ?? "", _dialogs, _status);
            if (source is null)
            {
                return;
            }
            int props = await Task.Run(() => BiomeTemplateMaker.Make(source.Folder, version, csv, progress));
            _template.ReloadList();
            if (props == 0)
            {
                _status.ShowError($"The template '{Path.GetFileName(csv)}' is empty: no props were found. Are these files from the chosen game version?");
                return;
            }
            _status.Show($"Biome template (csv) made ({props} props). Pick '{Path.GetFileName(csv)}' in the 'Biome template (csv)' dropdown to use it.");
            await _dialogs.TellAsync("Biome Template (CSV) Created",
                $"Saved {props} props to {csv}.\n\nSelect the template and enable ‘Generate from selected csv’ to use it.");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or FormatException)
        {
            Log.Error($"Making the biome template (csv) '{csv}' failed.", e);
            _status.ShowError($"No template made: {e.Message} (details in plumgen.log)");
        }
        finally
        {
            IsMaking = false;
        }
    }

    // prompt until the name contains only letters, digits and underscores. return null on cancellation.
    private async Task<string?> AskNameAsync(ImportGameVersion version)
    {
        while (true)
        {
            string? name = await _dialogs.AskTextAsync(new TextQuestion("Name the Biome Template (CSV)",
                $"Makes a biome template (csv) from the selected biome files in:\n{_folders.BiomesToImport}\n\nFiles made for: {GameVersionText.For(version)}.\n\n" +
                "Name for the new biome template (csv). Letters, numbers and _ only, no spaces, e.g. My_Lush_Template:", "Make CSV"));
            if (name is null)
            {
                return null;
            }
            name = name.Trim();
            if (BiomeTemplateMaker.IsValidName(name))
            {
                return name;
            }
            await _dialogs.TellAsync("Invalid Name",
                $"'{name}' can't be used. Use only letters, numbers and underscores, e.g. My_Lush_Template.");
        }
    }
}
