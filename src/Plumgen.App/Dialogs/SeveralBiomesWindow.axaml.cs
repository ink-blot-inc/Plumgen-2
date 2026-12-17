using Avalonia.Controls;

namespace Plumgen.App.Dialogs;

/// <summary>'generate several biomes': how many, and blend mode.</summary>
public sealed partial class SeveralBiomesWindow : Window
{
    public SeveralBiomesWindow()
    {
        InitializeComponent();
        GenerateButton.Click += (_, _) => Close(new SeveralBiomes((int)(Count.Value ?? 1), BlendMode.IsChecked == true));
        CancelButton.Click += (_, _) => Close(null);
        Opened += (_, _) =>
        {
            Activate();
            Count.Focus();
        };
    }
}
