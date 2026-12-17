using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Plumgen.Core.Preview;

namespace Plumgen.App.BuildBiomes;

/// <summary>
/// draws a square, top-down view of a <see cref="MapResult"/> at scale. outlines keep smaller props visible beneath
/// large models.
/// </summary>
public sealed class MapControl : Control
{
    public static readonly StyledProperty<MapResult?> MapProperty = AvaloniaProperty.Register<MapControl, MapResult?>(nameof(Map));

    public static readonly StyledProperty<PreviewHighlight?> HighlightProperty =
        AvaloniaProperty.Register<MapControl, PreviewHighlight?>(nameof(Highlight));

    public static readonly StyledProperty<bool> ShowPlayerProperty = AvaloniaProperty.Register<MapControl, bool>(nameof(ShowPlayer));

    static MapControl()
    {
        AffectsRender<MapControl>(MapProperty, HighlightProperty, ShowPlayerProperty);
    }

    public MapResult? Map
    {
        get => GetValue(MapProperty);
        set => SetValue(MapProperty, value);
    }

    public PreviewHighlight? Highlight
    {
        get => GetValue(HighlightProperty);
        set => SetValue(HighlightProperty, value);
    }

    /// <summary>shows the player at the centre of the map for scale.</summary>
    public bool ShowPlayer
    {
        get => GetValue(ShowPlayerProperty);
        set => SetValue(ShowPlayerProperty, value);
    }

    /// <summary>the mouse wheel over the map: +1 = zoom out, -1 = zoom in.</summary>
    public event Action<int>? ZoomRequested;

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        ZoomRequested?.Invoke(e.Delta.Y > 0 ? -1 : 1);
        e.Handled = true;
    }

    // fit a square to the available width.
    protected override Size MeasureOverride(Size availableSize)
    {
        double side = double.IsInfinity(availableSize.Width) ? 200 : availableSize.Width;
        if (!double.IsInfinity(availableSize.Height))
        {
            side = Math.Min(side, availableSize.Height);
        }
        return new Size(side, side);
    }

    public override void Render(DrawingContext context)
    {
        double size = Math.Min(Bounds.Width, Bounds.Height);
        var square = new Rect(0, 0, size, size);
        context.DrawRectangle(PreviewColors.Background, new Pen(PreviewColors.Border), square);
        if (Map is not { } map || size < 20)
        {
            return;
        }
        using (context.PushClip(square))
        {
            double px = size / map.Extent;
            var rings = new List<(Point Centre, double Radius, IBrush Color)>();
            var highlighted = new List<(Point Centre, double Radius)>();
            foreach (MapDot dot in map.Dots)
            {
                double r = Math.Max(dot.Diameter * px / 2, 0.9);
                var centre = new Point(dot.X * px, dot.Y * px);
                if (Highlight is { } h && h.Category == dot.Category && h.Index == dot.Index)
                {
                    highlighted.Add((centre, r));
                    continue;
                }
                IBrush color = Highlight is null ? PreviewColors.Of(dot.Category) : PreviewColors.Dimmed;
                if (r > 6) // outline the canopy and mark the trunk position.
                {
                    rings.Add((centre, r, color));
                    context.DrawEllipse(color, null, centre, 1.5, 1.5);
                }
                else
                {
                    context.DrawEllipse(color, null, centre, r, r);
                }
            }
            foreach ((Point centre, double r, IBrush color) in rings) // on top
            {
                context.DrawEllipse(null, new Pen(color), centre, r, r);
            }
            if (Highlight is { } highlight) // draw the selection last with a white border.
            {
                IBrush color = PreviewColors.Of(highlight.Category);
                foreach ((Point centre, double radius) in highlighted)
                {
                    double r = radius;
                    if (r > 6)
                    {
                        context.DrawEllipse(null, new Pen(color, 2), centre, r, r);
                        r = Math.Clamp(r, 2.5, 6);
                    }
                    r = Math.Max(r, 2.5);
                    context.DrawEllipse(color, new Pen(PreviewColors.White), centre, r, r);
                }
            }

            // scale bar, bottom left: about 1/4 of the map
            double bar = new double[] { 2, 5, 10, 20, 50, 100, 200 }.Where(b => b <= map.Extent / 4).DefaultIfEmpty(2).Max();
            context.DrawLine(new Pen(PreviewColors.Text, 2), new Point(6, size - 8), new Point(6 + (bar * px), size - 8));
            PreviewColors.DrawText(context, $"{bar.ToString(System.Globalization.CultureInfo.InvariantCulture)} m", 9 + (bar * px), size - 8, PreviewColors.White, bold: true, box: PreviewColors.Band);

            if (ShowPlayer) // the player in the middle, for scale (about 0.8 m wide)
            {
                var middle = new Point(size / 2, size / 2);
                double r = Math.Max(0.4 * px, 2);
                context.DrawEllipse(null, new Pen(PreviewColors.White, 2), middle, r, r);
                PreviewColors.DrawText(context, "you", middle.X + r + 4, middle.Y, PreviewColors.White, bold: true, box: PreviewColors.Band);
            }
        }
    }
}
