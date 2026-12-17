using Avalonia.Controls;

namespace Plumgen.App.Shell;

/// <summary>handles window events and delegates navigation to <see cref="MainWindowViewModel"/>.</summary>
public sealed partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
    }

    // confirm user-initiated closes when work is at risk. skip the prompt during shutdown or a programmatic close.
    protected override async void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);
        if (e.Cancel || e.IsProgrammatic || e.CloseReason == WindowCloseReason.OSShutdown || DataContext is not MainWindowViewModel main)
        {
            return;
        }
        e.Cancel = true; // the question is answered after this method returns
        if (await main.ConfirmQuitAsync())
        {
            Close();
        }
    }
}
