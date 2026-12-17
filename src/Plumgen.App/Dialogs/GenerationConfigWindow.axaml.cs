using Avalonia.Controls;

namespace Plumgen.App.Dialogs;

/// <summary>edits the generation settings in <see cref="BuildBiomes.GenerationConfigViewModel"/>.</summary>
public sealed partial class GenerationConfigWindow : Window
{
    public GenerationConfigWindow()
    {
        InitializeComponent();
        SaveButton.Click += (_, _) => Close(true);
        CancelButton.Click += (_, _) => Close(false);
        Opened += (_, _) => Activate();
    }
}
