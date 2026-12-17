using CommunityToolkit.Mvvm.Input;
using Plumgen.App.Dialogs;
using Plumgen.App.Shell;
using Plumgen.Core;
using Plumgen.Core.Biomes;
using Plumgen.Core.Editing;

namespace Plumgen.App.BuildBiomes;

/// <summary>
/// applies a value or expression to the selected attribute across multiple props. models and placements use the
/// selected list entry.
/// </summary>
/// <param name="selectedBiome">the selected biome (null if none).</param>
/// <param name="edited">called after the bulk edit, to show the changed props.</param>
public sealed partial class BulkEditViewModel(Project project, StatusBarViewModel status, IDialogService dialogs,
    EditHistory history, PropEditorViewModel editor, Func<Biome?> selectedBiome, Action edited) : ViewModelBase
{
    [RelayCommand]
    private async Task ApplyAsync()
    {
        if (selectedBiome() is not { } biome || editor.Prop is not { } prop || editor.Category is not { } category ||
            editor.SelectedAttribute is not { } row)
        {
            status.ShowError("First select a prop (panel 2) and an attribute (panel 3), and type the new value (or e.g. 1*2 to double every value).");
            return;
        }
        if (!TryReadChange(row.Attribute, prop, out BulkChange? change, out string? error))
        {
            status.ShowError(error);
            return;
        }

        BulkEditChoice? choice = await dialogs.AskBulkEditAsync(
            new BulkEditQuestion(change.AttributeName, change.Summary, biome.Name, project.Biomes.Count, category));
        if (choice is null || choice.Categories.Count == 0)
        {
            status.Show("Bulk edit cancelled.");
            return;
        }

        List<Biome> biomes = choice.AllBiomes ? [.. project.Biomes] : [biome];
        UndoPoint before = history.Before(biomes);
        int changed = change.ApplyTo(biomes, choice.Categories);
        history.Done($"Bulk edit {change.AttributeName}", before);
        edited();

        string lists = string.Join(", ", choice.Categories.Select(CategoryName));
        string where = choice.AllBiomes ? $"all {biomes.Count} biomes" : "the selected biome";
        status.Show($"Bulk edit done: {change.AttributeName} {change.Summary} for {lists} in {where} ({Props(changed)} changed).");
    }

    // read filename and placement from their lists and other attributes from the value field.
    private bool TryReadChange(PropAttribute attribute, Prop prop,
        [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out BulkChange? change,
        [System.Diagnostics.CodeAnalysis.NotNullWhen(false)] out string? error)
    {
        change = null;
        error = null;
        switch (attribute.Name)
        {
            case "Filename" when editor.Models.SelectedModel is { } model:
                change = BulkChange.Model(model.Path);
                return true;
            case "Filename":
                error = "To bulk-change Filename, first click the model you want in the Models list.";
                return false;
            case "Placement" when editor.Placements.SelectedPlacement is { } placement:
                change = BulkChange.Placement(placement);
                return true;
            case "Placement":
                error = "To bulk-change Placement, first click the placement you want in the Placement list.";
                return false;
            default:
                return BulkChange.TryFromValueBox(attribute, editor.EditText, prop, out change, out error);
        }
    }

    private static string CategoryName(PropCategory category) => category switch
    {
        PropCategory.DistantObjects => "Distant Objects",
        PropCategory.Landmarks => "Landmarks",
        PropCategory.Objects => "Objects",
        _ => "Detail Objects",
    };

    private static string Props(int count) => count == 1 ? "1 prop" : $"{count} props";
}
