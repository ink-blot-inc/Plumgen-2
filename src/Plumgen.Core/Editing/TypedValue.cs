using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.RegularExpressions;
using PythonTextFormat = Plumgen.Core.Common.PythonText;

namespace Plumgen.Core.Editing;

/// <summary>
/// accepts a number, a product or a word in the value field. allowed characters are letters, digits, periods, hyphens
/// and asterisks.
/// </summary>
public readonly partial record struct TypedValue(string Text, bool IsNumber, double Number, bool IsWholeNumber)
{
    /// <summary>
    /// formats the result for the next edit. preserve decimal precision because it controls the next arrow-key
    /// increment.
    /// </summary>
    public string PythonText => !IsNumber ? Text : IsWholeNumber ? PythonTextFormat.Repr(Number) : PythonTextFormat.FloatRepr(Biomes.PropNumbers.Round(Number));

    public static bool TryRead(string typed, out TypedValue value, [NotNullWhen(false)] out string? error)
    {
        string text = typed.Trim();
        value = new TypedValue(text, false, 0, false);
        if (!AllowedCharacters().IsMatch(text))
        {
            error = "Values can only contain numbers, letters, '.' and '-'. To multiply, use '*', e.g. 4*2.";
            return false;
        }
        error = null;

        Match product = Product().Match(text);
        if (product.Success)
        {
            if (TryReadNumber(product.Groups[1].Value, out double first, out bool firstWhole)
                && TryReadNumber(product.Groups[2].Value, out double second, out bool secondWhole))
            {
                value = new TypedValue(text, true, first * second, firstWhole && secondWhole);
            }
            return true;
        }
        if (TryReadNumber(text, out double number, out bool isWhole))
        {
            value = new TypedValue(text, true, number, isWhole);
        }
        return true;
    }

    // a decimal point marks a floating-point value even when the fractional part is zero.
    private static bool TryReadNumber(string text, out double number, out bool isWhole)
    {
        isWhole = long.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long whole);
        if (isWhole)
        {
            number = whole;
            return true;
        }
        return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out number) && double.IsFinite(number);
    }

    [GeneratedRegex(@"^[0-9a-zA-Z.*\-]+$")]
    private static partial Regex AllowedCharacters();

    [GeneratedRegex(@"^([\d.]+)\*([\d.]+)$")]
    private static partial Regex Product();
}
