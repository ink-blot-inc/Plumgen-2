using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace Plumgen.App.PlaceOnPlanets;

/// <summary>binds the spawner controls to <see cref="PlaceOnPlanetsViewModel"/>.</summary>
public sealed partial class PlaceOnPlanetsView : UserControl
{
    public PlaceOnPlanetsView()
    {
        InitializeComponent();
        // keep the list and its del button together so clicking del doesn't clear its own selection.
        TileTypeFileList.LostFocus += ClearWhenFocusLeaves;
        RemoveFromTileTypeButton.LostFocus += ClearWhenFocusLeaves;
        DetachedFromVisualTree += (_, _) => TileTypeFileList.UnselectAll();
        AddHandler(PointerPressedEvent, (_, e) =>
        {
            if (TileTypeFileList.SelectedIndex >= 0 && e.Source is Control target && !target.GetSelfAndVisualAncestors().Any(c =>
                c == TileTypeFileList || c == RemoveFromTileTypeButton))
            {
                TileTypeFileList.UnselectAll();
            }
        }, RoutingStrategies.Tunnel);
        // resolve the nearest help tag from the pointer event source, including dynamically created list rows.
        PointerMoved += (_, e) => ShowHelpFor(e.Source as Control);
        PointerExited += (_, _) => ShowHelpFor(null);
    }

    private void ClearWhenFocusLeaves(object? sender, RoutedEventArgs e)
    {
        Dispatcher.UIThread.Post(() =>
        {
            if (!TileTypeFileList.IsKeyboardFocusWithin && !RemoveFromTileTypeButton.IsKeyboardFocusWithin)
            {
                TileTypeFileList.UnselectAll();
            }
        });
    }

    private void ShowHelpFor(Control? control)
    {
        if (DataContext is not PlaceOnPlanetsViewModel step)
        {
            return;
        }
        for (Control? part = control; part is not null && part != this; part = part.GetVisualParent() as Control)
        {
            if (part.Tag is string tag && tag.StartsWith("help:", StringComparison.Ordinal) && PlaceOnPlanetsHelp.For(tag[5..]) is { } text)
            {
                step.HelpText = text;
                return;
            }
        }
        step.HelpText = PlaceOnPlanetsViewModel.HowTo;
    }
}
