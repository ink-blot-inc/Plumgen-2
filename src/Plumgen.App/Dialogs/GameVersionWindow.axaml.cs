using Avalonia.Controls;
using Plumgen.GameFiles.Import;

namespace Plumgen.App.Dialogs;

/// <summary>which game version the files in the import folder were made for (null: cancelled).</summary>
public sealed partial class GameVersionWindow : Window
{
    public GameVersionWindow()
    {
        InitializeComponent();
        WorldsPart2Button.Click += (_, _) => Close(ImportGameVersion.WorldsPart2OrLater);
        NextButton.Click += (_, _) => Close(ImportGameVersion.NextToWorldsPart1);
        BeforeNextButton.Click += (_, _) => Close(ImportGameVersion.BeforeNext);
        CancelButton.Click += (_, _) => Close(null);
        Opened += (_, _) =>
        {
            Activate();
            WorldsPart2Button.Focus();
        };
    }
}
