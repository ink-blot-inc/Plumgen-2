using Avalonia;
using Avalonia.Headless;

[assembly: AvaloniaTestApplication(typeof(Plumgen.App.Tests.TestApp))]

namespace Plumgen.App.Tests;

/// <summary>starts the app with its normal styles in headless mode for window and input tests.</summary>
public static class TestApp
{
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>().UseHeadless(new AvaloniaHeadlessPlatformOptions());
}
