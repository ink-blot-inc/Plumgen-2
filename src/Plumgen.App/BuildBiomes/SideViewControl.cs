using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Plumgen.Core.Preview;

namespace Plumgen.App.BuildBiomes;

/// <summary>
/// plots props by descending height. the axis is linear to 40 m and logarithmic from 40 to 800 m. the solid bar shows
/// minimum height and the outline extends to maximum height.
/// </summary>
public sealed class SideViewControl : Control
{
    private const double Linear = 40, Top = 800, BandHeight = 34, PlayerHeight = 1.8;

    public static readonly StyledProperty<IReadOnlyList<PropHeight>?> HeightsProperty =
        AvaloniaProperty.Register<SideViewControl, IReadOnlyList<PropHeight>?>(nameof(Heights));

    public static readonly StyledProperty<ScaleGap?> GapProperty = AvaloniaProperty.Register<SideViewControl, ScaleGap?>(nameof(Gap));

    public static readonly StyledProperty<PreviewHighlight?> HighlightProperty =
        AvaloniaProperty.Register<SideViewControl, PreviewHighlight?>(nameof(Highlight));

    // horizontal bounds for pointer hit testing.
    private readonly List<(double Left, double Right, PropHeight Prop)> _columns = [];

    static SideViewControl()
    {
        AffectsRender<SideViewControl>(HeightsProperty, GapProperty, HighlightProperty);
    }

    public IReadOnlyList<PropHeight>? Heights
    {
        get => GetValue(HeightsProperty);
        set => SetValue(HeightsProperty, value);
    }

    public ScaleGap? Gap
    {
        get => GetValue(GapProperty);
        set => SetValue(GapProperty, value);
    }

    public PreviewHighlight? Highlight
    {
        get => GetValue(HighlightProperty);
        set => SetValue(HighlightProperty, value);
    }

    /// <summary>the mouse moved over a bar (null: over none).</summary>
    public event Action<PropHeight?>? Hovered;

    /// <summary>a bar was clicked.</summary>
    public event Action<PropHeight>? Picked;

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        Hovered?.Invoke(ColumnAt(e.GetPosition(this).X));
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        Hovered?.Invoke(null);
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (ColumnAt(e.GetPosition(this).X) is { } column)
        {
            Picked?.Invoke(column);
        }
    }

    private PropHeight? ColumnAt(double x) => _columns.FirstOrDefault(column => column.Left <= x && x <= column.Right).Prop;

    public override void Render(DrawingContext context)
    {
        _columns.Clear();
        double width = Bounds.Width, height = Bounds.Height;
        context.DrawRectangle(PreviewColors.Background, new Pen(PreviewColors.Border), new Rect(0, 0, width, height));
        if (width < 30 || height < 80)
        {
            return;
        }
        double ground = height - 3, top = 2;
        double Y(double metres) => YOf(metres, ground, top);

        // shade the logarithmic part of the axis.
        context.DrawRectangle(PreviewColors.Band, null, new Rect(1, top, width - 2, Y(Linear) - top));
        PreviewColors.DrawText(context, "40-800 m", width - 2, top + 5, PreviewColors.Muted, 7, alignRight: true);
        foreach (double metres in new double[] { 10, 20, 30, Linear }) // scale lines (labels on the right: the short props are there)
        {
            context.DrawLine(new Pen(PreviewColors.Border), new Point(1, Y(metres)), new Point(width - 1, Y(metres)));
            PreviewColors.DrawText(context, $"{metres.ToString(System.Globalization.CultureInfo.InvariantCulture)} m", width - 2, Y(metres) - 5, PreviewColors.Muted, 7, alignRight: true);
        }
        context.DrawLine(new Pen(PreviewColors.Muted), new Point(1, ground + 1), new Point(width - 1, ground + 1));

        // a 1.8 m player silhouette provides scale beside the shortest props.
        double player = width - 5, head = 2.5;
        context.DrawLine(new Pen(PreviewColors.White, 3), new Point(player, ground), new Point(player, Y(PlayerHeight) + (head * 2)));
        context.DrawEllipse(PreviewColors.White, null, new Point(player, Y(PlayerHeight) + head), head, head);
        PreviewColors.DrawText(context, "you", width - 2, Y(PlayerHeight) - 6, PreviewColors.White, 7, alignRight: true);

        List<PropHeight> props = (Heights ?? []).OrderByDescending(h => h.High).ThenByDescending(h => h.Low).ToList();
        if (props.Count > 0)
        {
            double left = 3, right = width - 12;
            double step = (right - left) / props.Count;
            double bar = Math.Max(Math.Min(step - (step >= 3 ? 1 : 0), 14), 1);
            for (int n = 0; n < props.Count; n++)
            {
                PropHeight prop = props[n];
                double x0 = left + (n * step);
                bool selected = Highlight is { } h && h.Category == prop.Category && h.Index == prop.Index;
                IBrush color = Highlight is null || selected ? PreviewColors.Of(prop.Category) : PreviewColors.Dimmed;
                double yLow = Math.Min(Y(prop.Low), ground - 1), yHigh = Math.Min(Y(prop.High), ground - 1);
                context.DrawRectangle(color, selected ? new Pen(PreviewColors.White) : null, new Rect(x0, yLow, bar, ground - yLow));
                if (yLow - yHigh >= 1) // use a dashed outline for estimated model heights.
                {
                    var outline = new Pen(selected ? PreviewColors.White : color, dashStyle: prop.Known ? null : new DashStyle([2, 2], 0));
                    context.DrawRectangle(null, outline, new Rect(x0, yHigh, bar, yLow - yHigh));
                }
                _columns.Add((x0 - (step / 2) + (bar / 2), x0 + (step / 2) + (bar / 2), prop));
            }
        }

        if (Gap is { } gap) // mark the two heights that bound the gap.
        {
            var red = new Pen(PreviewColors.Red, dashStyle: new DashStyle([4, 2], 0));
            context.DrawLine(red, new Point(1, Y(gap.Below)), new Point(width - 1, Y(gap.Below)));
            context.DrawLine(red, new Point(1, Y(gap.Above)), new Point(width - 1, Y(gap.Above)));
            if (Y(gap.Below) - Y(gap.Above) > 14)
            {
                PreviewColors.DrawText(context, "gap", width - 2, (Y(gap.Below) + Y(gap.Above)) / 2, PreviewColors.Red, 8, bold: true, alignRight: true);
            }
        }
    }

    // height in metres -> y: linear up to 40 m, then log up to 800 m in the top band
    private static double YOf(double metres, double ground, double top)
    {
        double linearTop = top + BandHeight;
        if (metres <= Linear)
        {
            return ground - ((ground - linearTop) * Math.Max(metres, 0) / Linear);
        }
        double share = Math.Log10(metres / Linear) / Math.Log10(Top / Linear);
        return linearTop - (BandHeight * Math.Min(share, 1.0));
    }
}
