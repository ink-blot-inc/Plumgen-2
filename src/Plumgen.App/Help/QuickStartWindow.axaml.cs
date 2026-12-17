using Avalonia.Controls;

namespace Plumgen.App.Help;

/// <summary>the quick start guide (<see cref="QuickStartGuide"/>).</summary>
public sealed partial class QuickStartWindow : Window
{
    public QuickStartWindow()
    {
        InitializeComponent();
        Sections.ItemsSource = QuickStartGuide.Sections;
        CloseButton.Click += (_, _) => Close(true);
    }
}
