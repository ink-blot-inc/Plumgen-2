using Avalonia.Controls;

namespace Plumgen.App.About;

/// <summary>binds the about window to <see cref="AboutViewModel"/>.</summary>
public sealed partial class AboutWindow : Window
{
    public AboutWindow()
    {
        InitializeComponent();
        CloseButton.Click += (_, _) => Close(true);
    }
}
