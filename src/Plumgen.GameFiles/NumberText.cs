using System.Globalization;

namespace Plumgen.GameFiles;

/// <summary>
/// formats numbers with a decimal point and omits redundant fractional zeros for consistent exports across locales.
/// </summary>
public static class NumberText
{
    public static double Parse(string text) =>
        double.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture);

    public static bool TryParse(string text, out double value) =>
        double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value);

    /// <summary>the shortest text that reads back as the same number: 0.5 -> "0.5", 128.0 -> "128".</summary>
    public static string Format(double value) => value.ToString("R", CultureInfo.InvariantCulture);
}
