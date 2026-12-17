using Avalonia.Controls;

namespace Plumgen.App.Dialogs;

public sealed partial class ImportReviewWindow : Window
{
    public ImportReviewWindow()
    {
        InitializeComponent();
        ContinueButton.Click += (_, _) => Close(true);
        CancelButton.Click += (_, _) => Close(false);
    }
}
