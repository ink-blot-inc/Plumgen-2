using Avalonia.Controls;

namespace Plumgen.App.Dialogs;

/// <summary>the window of a <see cref="PickQuestion"/>: a list to pick from (ctrl/shift+click for several).</summary>
public sealed partial class PickWindow : Window
{
    // needed by the xaml loader; the app uses the other constructor
    public PickWindow()
    {
        InitializeComponent();
    }

    public PickWindow(PickQuestion question) : this()
    {
        Title = question.Title;
        MessageText.Text = question.Message;
        PickButton.Content = question.PickButton;
        Items.ItemsSource = question.Items;
        Items.SelectionChanged += (_, _) => PickButton.IsEnabled = Items.SelectedItems?.Count > 0;
        PickButton.Click += (_, _) => Close(Picked());
        Items.DoubleTapped += (_, _) => Close(Picked()); // a double-click picks that item
        CancelButton.Click += (_, _) => Close(null);
        Opened += (_, _) =>
        {
            Activate();
            Items.Focus();
        };
    }

    // in the list's order, however they were clicked
    private List<string> Picked() =>
        Items.SelectedItems?.OfType<string>().OrderBy(item => Items.Items.IndexOf(item)).ToList() ?? [];
}
