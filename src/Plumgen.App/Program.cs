using Avalonia;
using Plumgen.GameFiles;

namespace Plumgen.App;

internal static class Program
{
    // initialize avalonia before accessing the ui thread.
    [STAThread]
    public static void Main(string[] args)
    {
        if (args is ["--libmbin", string version])
        {
            Environment.ExitCode = GameFiles.MbinCompiler.LibMbinWorker.Run(version);
            return;
        }
        // log unhandled errors before shutdown.
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            Log.Error("PLUMGEN crashed.", e.ExceptionObject as Exception);
        // record faults from background tasks whose exceptions were never observed.
        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            Log.Error("A background task failed.", e.Exception);
            e.SetObserved();
        };

        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    // shared avalonia configuration for the app, designer and ui tests.
    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
#if DEBUG
            .WithDeveloperTools()
#endif
            .WithInterFont()
            .LogToTrace();
}
