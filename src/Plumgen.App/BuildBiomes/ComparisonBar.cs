using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Plumgen.App.BuildBiomes;

/// <summary>
/// compares one metric on a log scale. the shaded bands cover the middle 80% and 50% of vanilla values. the line marks
/// a typical value and the dot marks this biome. a hollow dot denotes zero.
/// </summary>
public sealed class ComparisonBar : Control
{
    public static readonly StyledProperty<IReadOnlyList<double>?> VanillaAmountsProperty =
        AvaloniaProperty.Register<ComparisonBar, IReadOnlyList<double>?>(nameof(VanillaAmounts));

    public static readonly StyledProperty<double?> AmountProperty = AvaloniaProperty.Register<ComparisonBar, double?>(nameof(Amount));

    static ComparisonBar()
    {
        AffectsRender<ComparisonBar>(VanillaAmountsProperty, AmountProperty);
    }

    /// <summary>positive vanilla values in ascending order.</summary>
    public IReadOnlyList<double>? VanillaAmounts
    {
        get => GetValue(VanillaAmountsProperty);
        set => SetValue(VanillaAmountsProperty, value);
    }

    public double? Amount
    {
        get => GetValue(AmountProperty);
        set => SetValue(AmountProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize) => new(double.IsInfinity(availableSize.Width) ? 200 : availableSize.Width, 26);

    public override void Render(DrawingContext context)
    {
        double width = Bounds.Width, middle = Bounds.Height / 2;
        if (width < 20 || VanillaAmounts is not { Count: > 0 } values)
        {
            return;
        }
        double low = values[0] / 2;
        double high = Math.Max(values[^1], Amount ?? 0) * 1.5;
        double X(double value) => 6 + ((width - 12) * (Math.Log10(Math.Max(value, low)) - Math.Log10(low)) / (Math.Log10(high) - Math.Log10(low)));
        double At(double share) => values[Math.Min((int)(share * values.Count), values.Count - 1)];

        context.DrawLine(new Pen(PreviewColors.Border, 2), new Point(6, middle), new Point(width - 6, middle));
        context.DrawRectangle(PreviewColors.Raised, null, new Rect(new Point(X(At(0.1)), middle - 5), new Point(X(At(0.9)), middle + 5)));
        context.DrawRectangle(PreviewColors.BorderFocus, null, new Rect(new Point(X(At(0.25)), middle - 5), new Point(X(At(0.75)), middle + 5)));
        context.DrawLine(new Pen(PreviewColors.Text, 2), new Point(X(At(0.5)), middle - 9), new Point(X(At(0.5)), middle + 9));
        if (Amount is > 0 and double amount)
        {
            context.DrawEllipse(PreviewColors.Accent, new Pen(PreviewColors.Band, 2), new Point(X(amount), middle), 6, 6);
        }
        else if (Amount is not null) // plot zero separately because the axis is logarithmic.
        {
            context.DrawEllipse(null, new Pen(PreviewColors.Accent, 2), new Point(6, middle), 5, 5);
        }
    }
}
