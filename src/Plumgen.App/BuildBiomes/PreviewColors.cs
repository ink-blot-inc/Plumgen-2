using System.Globalization;
using Avalonia;
using Avalonia.Media;
using Plumgen.Core.Biomes;

namespace Plumgen.App.BuildBiomes;

/// <summary>shared preview palette and text rendering.</summary>
internal static class PreviewColors
{
    public static readonly IBrush Background = Brush("#222c37");
    public static readonly IBrush Band = Brush("#161d26");
    public static readonly IBrush Raised = Brush("#242e39");
    public static readonly IBrush Border = Brush("#2c3743");
    public static readonly IBrush BorderFocus = Brush("#56677a");
    public static readonly IBrush Text = Brush("#ebe7dc");
    public static readonly IBrush Muted = Brush("#8f9ba7");
    public static readonly IBrush Accent = Brush("#bba5fa");
    public static readonly IBrush Dimmed = Brush("#3a4654"); // the other props while one is highlighted
    public static readonly IBrush Red = Brush("#f25c5c");
    public static readonly IBrush White = Brushes.White;

    /// <summary>each list's colour on the map, the side view and the legend.</summary>
    public static IBrush Of(PropCategory category) => category switch
    {
        PropCategory.DistantObjects => DistantObjects,
        PropCategory.Landmarks => Landmarks,
        PropCategory.Objects => Objects,
        _ => DetailObjects,
    };

    public static readonly IBrush DistantObjects = Brush("#8ea4ff");
    public static readonly IBrush Landmarks = Brush("#ef99c2");
    public static readonly IBrush Objects = Brush("#5cc98a");
    public static readonly IBrush DetailObjects = Brush("#62cbd2");

    /// <summary>draws <paramref name="text"/> with its left (or right) side at x, centred on y.</summary>
    public static Rect DrawText(DrawingContext context, string text, double x, double y, IBrush brush, double size = 9,
        bool bold = false, bool alignRight = false, IBrush? box = null)
    {
        var formatted = new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            new Typeface(FontFamily.Default, weight: bold ? FontWeight.Bold : FontWeight.Normal), size, brush);
        var origin = new Point(alignRight ? x - formatted.Width : x, y - (formatted.Height / 2));
        var bounds = new Rect(origin, new Size(formatted.Width, formatted.Height));
        if (box is not null) // keep labels legible over dense clusters of props.
        {
            context.DrawRectangle(box, new Pen(Border), bounds.Inflate(new Thickness(3, 1)));
        }
        context.DrawText(formatted, origin);
        return bounds;
    }

    private static SolidColorBrush Brush(string color) => new(Color.Parse(color));
}
