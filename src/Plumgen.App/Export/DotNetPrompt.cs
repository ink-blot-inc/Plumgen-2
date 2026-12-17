using Plumgen.App.Dialogs;
using Plumgen.App.Shell;
using Plumgen.GameFiles.MbinCompiler;

namespace Plumgen.App.Export;

/// <summary>
/// offers installation and retry if the selected compiler requires a missing .net runtime. each retry checks again
/// without restarting plumgen.
/// </summary>
internal static class DotNetPrompt
{
    /// <summary>returns the latest runtime check, including a missing runtime if the user cancels.</summary>
    public static async Task<DotNetCheck> EnsureAsync(IMbinCompiler mbinCompiler, IDialogService dialogs, StatusBarViewModel status)
    {
        DotNetCheck check = await Task.Run(() => mbinCompiler.CheckDotNetAsync());
        bool triedAgain = false;
        while (check.DotNetMissing)
        {
            string first = triedAgain
                ? $"PLUMGEN still can't find the {check.RuntimeName}. If the installer is still running, wait for it to finish. " +
                  "Make sure it's the x64 version of the '.NET Runtime'.\n\n"
                : "";
            Answer answer = await dialogs.AskAsync(new Question($"{check.RuntimeName} Needed",
                $"{first}To export, PLUMGEN runs MBINCompiler (the community tool that converts mod files for the game). MBINCompiler " +
                $"needs Microsoft's free {check.RuntimeName}, which isn't installed on this PC.\n\n" +
                "1. Click 'Open Download Page' and install the '.NET Runtime' for Windows x64 (not the SDK).\n" +
                "2. Come back and click 'Try Again'.\n\nYour biomes stay as they are: there's no need to restart PLUMGEN.",
                ["Open Download Page", "Try Again", "Cancel"]));
            switch (answer.Button)
            {
                case 0:
                    dialogs.OpenInSystem(check.DownloadPage); // allow another check after installation.
                    break;
                case 1:
                    triedAgain = true;
                    check = await Task.Run(() => mbinCompiler.CheckDotNetAsync());
                    break;
                default:
                    status.Show($"Export cancelled: MBINCompiler needs the {check.RuntimeName} (see step 3).");
                    return check;
            }
        }
        return check;
    }
}
