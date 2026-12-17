using Avalonia.Controls;
using Plumgen.Core.Biomes;

namespace Plumgen.App.Dialogs;

/// <summary>selects the biomes and prop lists for a <see cref="BulkEditQuestion"/>.</summary>
public sealed partial class BulkEditWindow : Window
{
    // needed by the xaml loader; the app uses the other constructor
    public BulkEditWindow()
    {
        InitializeComponent();
    }

    public BulkEditWindow(BulkEditQuestion question) : this()
    {
        Title = $"Bulk Edit - {question.AttributeName}";
        Heading.Text = $"Change {question.AttributeName} on many props at once";
        ChangeText.Text = $"{question.AttributeName}: {question.Change}";
        SelectedBiomeOnly.Content = $"Only the selected biome ({question.SelectedBiome})";
        AllBiomes.Content = $"All {question.BiomeCount} biomes";

        var checkBoxes = new Dictionary<PropCategory, CheckBox>
        {
            [PropCategory.DistantObjects] = DistantObjects,
            [PropCategory.Landmarks] = Landmarks,
            [PropCategory.Objects] = Objects,
            [PropCategory.DetailObjects] = DetailObjects,
        };
        checkBoxes[question.SelectedCategory].IsChecked = true;
        // at least one list must be ticked
        foreach (CheckBox checkBox in checkBoxes.Values)
        {
            checkBox.IsCheckedChanged += (_, _) => ApplyButton.IsEnabled = checkBoxes.Values.Any(box => box.IsChecked == true);
        }

        ApplyButton.Click += (_, _) => Close(new BulkEditChoice(
            AllBiomes.IsChecked == true,
            checkBoxes.Where(pair => pair.Value.IsChecked == true).Select(pair => pair.Key).ToList()));
        CancelButton.Click += (_, _) => Close(null);
        // the keyboard focus on 'apply' (so enter applies, escape cancels)
        Opened += (_, _) =>
        {
            Activate();
            ApplyButton.Focus();
        };
    }
}
