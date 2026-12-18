using System.Globalization;
using Plumgen.Core.Common;

namespace Plumgen.Core.Editing;

/// <summary>
/// adjusts the last displayed decimal place or toggles a boolean value. the change applies to the text field until
/// saved.
/// </summary>
public static class ValueNudge
{
    public static NudgeResult Up(string text) => Nudge(text, +1);

    public static NudgeResult Down(string text) => Nudge(text, -1);

    private static NudgeResult Nudge(string text, int direction)
    {
        string trimmed = text.Trim();
        if (trimmed.Length == 0)
        {
            return NudgeResult.Message("Select an attribute in panel III first, then use ▲/▼ to change its value.");
        }
        if (long.TryParse(trimmed, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long whole))
        {
            return NudgeResult.Changed((whole + direction).ToString(CultureInfo.InvariantCulture));
        }
        if (double.TryParse(trimmed, NumberStyles.Float, CultureInfo.InvariantCulture, out double number) && double.IsFinite(number))
        {
            // the step is one unit in the last decimal of the number's shortest form (2.0 counts as one decimal)
            string shortest = number.ToString("R", CultureInfo.InvariantCulture);
            int dot = shortest.IndexOf('.');
            int decimals = shortest.Contains('E') ? 0 : dot < 0 ? 1 : shortest.Length - dot - 1;
            if (decimals > 0)
            {
                // preserve the step size across whole numbers, e.g. 1.9 advances to 2.0.
                double changed = PythonText.Round(number + direction * Math.Pow(10, -decimals), decimals);
                return NudgeResult.Changed(PythonText.FloatRepr(changed));
            }
        }
        if (trimmed.Equals("TRUE", StringComparison.OrdinalIgnoreCase) || trimmed.Equals("FALSE", StringComparison.OrdinalIgnoreCase))
        {
            return NudgeResult.Changed(direction > 0 ? "TRUE" : "FALSE");
        }
        return NudgeResult.Message("▲/▼ only work on numbers and TRUE/FALSE values. Type other values directly.");
    }
}

/// <summary>the new text for the value box, or a message saying why it didn't change.</summary>
public sealed record NudgeResult(string? NewText, string? Explanation)
{
    public static NudgeResult Changed(string newText) => new(newText, null);

    public static NudgeResult Message(string explanation) => new(null, explanation);
}
