using Avalonia.Threading;
using Plumgen.App.Dialogs;
using Plumgen.App.Shell;
using Plumgen.App.Export;
using Plumgen.GameFiles;
using Plumgen.GameFiles.Import;

namespace Plumgen.App.BuildBiomes;

/// <summary>
/// reviews all import sources before extraction or conversion. used for imports, template creation and bulk updates.
/// </summary>
internal static class ImportFolderChecks
{
    internal static async Task<BiomeImportSource?> PrepareAsync(ImportPlan plan, string version, IDialogService dialogs, StatusBarViewModel status)
    {
        try
        {
            using var progress = new ImportStatus<WorkProgress>(status, p => $"({p.Current}/{p.Total}) {p.Message}");
            var updates = ExportServices.Real().Updates;
            status.Show("Preparing the selected files…");
            return await Task.Run(() => BiomeImportSource.PrepareAsync(plan, version, updates,
                tag => Dispatcher.UIThread.InvokeAsync(() => dialogs.ConfirmAsync("Read Older Biomes?",
                    $"These files need libMBIN {tag}. Download it from the MBINCompiler project on GitHub?\n\n" +
                    "PLUMGEN will keep it for compatible imports. Your export version stays the same.")),
                progress));
        }
        catch (OperationCanceledException e) when (e is not TaskCanceledException)
        {
            status.Show("Import cancelled. Your files and project are unchanged.");
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
        {
            Log.Warning("Compatibility download failed.", e);
            status.ShowError("Couldn't download the older library. Try again or import decompiled MXML or EXML.");
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            Log.Warning("Couldn't prepare the biome files.", e);
            status.ShowError($"Import stopped. {e.Message}");
        }
        return null;
    }

    public static async Task<ImportPlan?> ChooseAsync(string folder, IDialogService dialogs, StatusBarViewModel status,
        string purpose, bool alwaysReview = false)
    {
        try
        {
            status.Show("Looking for biome folders…");
            var plan = await Task.Run(() => ImportPlan.Scan(folder));
            if (plan.Mods.Count == 0)
            {
                status.ShowError($"Nothing to {purpose}. Copy a BIOMES folder, mod folder or .pak file into '{folder}' and try again.");
                return null;
            }
            if (alwaysReview || plan.NeedsReview || plan.SelectedCount > ImportPlan.MaxSelectedFiles)
            {
                var review = new ImportReviewViewModel(plan);
                if (!await dialogs.ReviewImportAsync(review) || !review.CanContinue)
                {
                    status.Show("Nothing imported.");
                    return null;
                }
            }
            return plan;
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            Log.Warning("Couldn't scan Imports.", e);
            status.ShowError($"Couldn't read Imports. {e.Message}");
            return null;
        }
    }
}
