using Avalonia.Controls;
using Avalonia.Input;

namespace Plumgen.App.BuildBiomes;

public sealed partial class BuildBiomesView : UserControl
{
    public BuildBiomesView()
    {
        InitializeComponent();
        // forward map zoom and side-view pointer events to the preview.
        MainMap.ZoomRequested += step => Preview?.Zoom(step);
        SideView.Hovered += column => Preview?.Hover(column);
        SideView.Picked += column => Preview?.Pick(column);
    }

    private PreviewViewModel? Preview => (DataContext as BuildBiomesViewModel)?.Preview;

    private PropEditorViewModel? Editor => (DataContext as BuildBiomesViewModel)?.Editor;

    private BiomeListViewModel? _biomes;

    // route f2 and ctrl+f to the corresponding text fields.
    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_biomes is not null)
        {
            _biomes.FocusRequested -= FocusBox;
        }
        _biomes = (DataContext as BuildBiomesViewModel)?.Biomes;
        if (_biomes is not null)
        {
            _biomes.FocusRequested += FocusBox;
        }
    }

    private void FocusBox(BiomeListBox which)
    {
        TextBox box = which == BiomeListBox.Rename ? RenameBox : SearchBox;
        box.Focus();
        box.SelectAll();
    }

    // double-click runs the same command as the list's use button.

    private void ModelList_DoubleTapped(object? sender, TappedEventArgs e) => Run(Editor?.Models.UseCommand);

    private void PlacementList_DoubleTapped(object? sender, TappedEventArgs e) => Run(Editor?.Placements.UseCommand);

    private void SuggestionList_DoubleTapped(object? sender, TappedEventArgs e) => Run(Editor?.Suggestions.UseCommand);

    private static void Run(System.Windows.Input.ICommand? command)
    {
        if (command?.CanExecute(null) == true)
        {
            command.Execute(null);
        }
    }
}
