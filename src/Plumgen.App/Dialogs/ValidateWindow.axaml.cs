using Avalonia.Controls;
using Avalonia.Input;
using Plumgen.App.BuildBiomes;

namespace Plumgen.App.Dialogs;

/// <summary>returns true when the user confirms the options in <see cref="ValidateOptionsViewModel"/>.</summary>
public sealed partial class ValidateWindow : Window
{
    public ValidateWindow()
    {
        InitializeComponent();
        ValidateButton.Click += (_, _) => Close(true);
        CancelButton.Click += (_, _) => Close(false);
        Opened += (_, _) =>
        {
            Activate();
            ValidateButton.Focus();
        };
    }

    // show the description of the hovered option.
    private void OnOptionPointerEntered(object? sender, PointerEventArgs e)
    {
        if (DataContext is ValidateOptionsViewModel options && (sender as Control)?.DataContext is OptionChoice option)
        {
            options.ShowHelp(option);
        }
    }
}
