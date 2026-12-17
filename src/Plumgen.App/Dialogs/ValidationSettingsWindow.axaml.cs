using Avalonia.Controls;
using Avalonia.VisualTree;
using Plumgen.App.BuildBiomes;

namespace Plumgen.App.Dialogs;

/// <summary>accepts changes to <see cref="ValidationSettingsViewModel"/> only when all values are in range.</summary>
public sealed partial class ValidationSettingsWindow : Window
{
    public ValidationSettingsWindow()
    {
        InitializeComponent();
        SaveButton.Click += (_, _) =>
        {
            if (DataContext is not ValidationSettingsViewModel editor)
            {
                return;
            }
            if (editor.Result() is not null)
            {
                Close(true);
            }
            else if (this.GetVisualDescendants().OfType<TextBox>().FirstOrDefault(box => box.DataContext == editor.InvalidRow) is { } input)
            {
                input.Focus();
                input.SelectAll();
                input.BringIntoView();
            }
        };
        CancelButton.Click += (_, _) => Close(false);
        Opened += (_, _) => Activate();
    }
}
