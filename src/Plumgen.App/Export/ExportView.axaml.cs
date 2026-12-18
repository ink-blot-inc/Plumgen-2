using Avalonia.Controls;

namespace Plumgen.App.Export;

public sealed partial class ExportView : UserControl
{
    public ExportView()
    {
        InitializeComponent();
    }
}

/// <summary>the command updates the check mark only after the user agrees.</summary>
public sealed class CustomTreeCheckBox : CheckBox
{
    protected override Type StyleKeyOverride => typeof(CheckBox);

    protected override void Toggle()
    {
        // leave the one-way binding in charge while the dialog is open.
    }
}
