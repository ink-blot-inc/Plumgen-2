using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using Plumgen.App.Dialogs;
using Plumgen.App.Shell;
using Plumgen.Core;
using Plumgen.GameFiles;
using Plumgen.GameFiles.Settings;

namespace Plumgen.App;

/// <summary>
/// initializes logging, workspace folders and settings, then connects the view models to the main window.
/// </summary>
public sealed partial class App : Application
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            AppFolders folders = AppFolders.ForCurrentUser(AppContext.BaseDirectory, Environment.ProcessPath);
            StartLog(folders);
            Log.Info($"PLUMGEN {AppInfo.Version} started.");
            var status = new StatusBarViewModel();
            CreateFolders(folders, status);
            UserSettings settings;
            string? settingsPath = folders.SettingsFile;
            try
            {
                settings = UserSettings.Load(settingsPath);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                Log.Error("Cannot read settings.", e);
                status.ShowError("Cannot read settings. Check folder permissions and restart. Automatic compiler checks are off.");
                settings = new UserSettings { DisableCompilerUpdateChecks = true };
                settingsPath = null;
            }
            Log.Info($"MBINCompiler version in the settings: '{settings.MbinCompilerVersion}'");

            // report unhandled ui errors and keep the event loop running.
            Dispatcher.UIThread.UnhandledException += (_, e) =>
            {
                Log.Error("Unexpected error.", e.Exception);
                status.ShowError($"Something went wrong: {e.Exception.Message} (details in plumgen.log)");
                e.Handled = true;
            };

            // resolve the dialog owner when the dialog opens.
            var dialogs = new DialogService(() => desktop.MainWindow);
            var main = new MainWindowViewModel(new Project(), folders, status, dialogs, new SettingsStore(settings, settingsPath, canSave: settingsPath is not null));
            desktop.MainWindow = new MainWindow { DataContext = main };
        }

        base.OnFrameworkInitializationCompleted();
    }

    // start logging before creating the remaining workspace folders.
    private static void StartLog(AppFolders folders)
    {
        try
        {
            Directory.CreateDirectory(folders.AppData);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // folder creation reports the failure if logging is unavailable.
        }
        Log.Start(folders.LogFile);
    }

    private static void CreateFolders(AppFolders folders, StatusBarViewModel status)
    {
        try
        {
            folders.CreateMissingFolders();
            // install the bundled presets and templates.
            folders.CopyShippedFiles();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Log.Error($"Couldn't create PLUMGEN's folders in {folders.UserFiles} and {folders.AppData}.", e);
            status.ShowError($"PLUMGEN can't write to its folders ({folders.UserFiles}). If it's in a protected folder (e.g. Program Files), move it to one you can write to, e.g. Documents.");
        }
    }
}
