using System.Globalization;
using System.Numerics;
using System.Text;

namespace Plumgen.Core.Common;

/// <summary>text conventions shared with plumgen 1.</summary>
public static class PythonText
{
    /// <summary>
    /// python's str.title(): the first letter of every run of letters in upper case, the others in lower case.
    /// "barrenobjectsfull" -> "barrenobjectsfull", "lush2objects" -> "lush2objects".
    /// </summary>
    public static string Title(string text)
    {
        var result = new StringBuilder(text.Length);
        bool previousWasLetter = false;
        foreach (char c in text)
        {
            result.Append(char.IsLetter(c) ? (previousWasLetter ? char.ToLowerInvariant(c) : char.ToUpperInvariant(c)) : c);
            previousWasLetter = char.IsLetter(c);
        }
        return result.ToString();
    }

    /// <summary>
    /// python's f"{value:g}": up to 6 significant digits, no trailing zeros, and scientific notation for very small or
    /// big numbers. 0.0015 -> "0.0015", 3.0 -> "3", 1e-05 -> "1e-05", 1234567 -> "1.23457e+06".
    /// </summary>
    public static string FormatG(double value)
    {
        if (value == 0 || double.IsNaN(value) || double.IsInfinity(value))
        {
            return value == 0 ? "0" : value.ToString(CultureInfo.InvariantCulture).ToLowerInvariant();
        }
        // choose the notation after rounding to six significant digits.
        string scientific = value.ToString("E5", CultureInfo.InvariantCulture); // e.g. "1.23457e+006"
        int exponent = int.Parse(scientific[(scientific.IndexOf('E') + 1)..], CultureInfo.InvariantCulture);
        if (exponent < -4 || exponent >= 6)
        {
            string mantissa = scientific[..scientific.IndexOf('E')].TrimEnd('0').TrimEnd('.');
            return $"{mantissa}e{(exponent < 0 ? '-' : '+')}{Math.Abs(exponent):00}";
        }
        int decimals = Math.Max(5 - exponent, 0);
        string fixedText = value.ToString("F" + decimals.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
        return fixedText.Contains('.') ? fixedText.TrimEnd('0').TrimEnd('.') : fixedText;
    }

    /// <summary>
    /// matches python 3.12's compensated floating-point sum. small rounding differences can affect comparisons with
    /// vanilla biomes.
    /// </summary>
    public static double Sum(IEnumerable<double> values)
    {
        double total = 0, compensation = 0;
        foreach (double value in values)
        {
            double next = total + value;
            compensation += Math.Abs(total) >= Math.Abs(value) ? (total - next) + value : (value - next) + total;
            total = next;
        }
        return total + compensation;
    }

    /// <summary>
    /// rounds the exact binary value to <paramref name="digits"/> decimal places, breaking ties to even. scaling
    /// first can introduce a false tie, as in <c>round(2.675, 2)</c>, which python evaluates to 2.67.
    /// </summary>
    public static double Round(double value, int digits)
    {
        if (value == 0 || double.IsNaN(value) || double.IsInfinity(value))
        {
            return value;
        }
        // value = mantissa x 2^exponent exactly; value x 10^digits as the fraction numerator / denominator
        long bits = BitConverter.DoubleToInt64Bits(Math.Abs(value));
        int exponentBits = (int)((bits >> 52) & 0x7FF);
        long mantissa = bits & 0xFFFFFFFFFFFFFL;
        int exponent;
        if (exponentBits == 0)
        {
            exponent = -1074; // subnormal
        }
        else
        {
            mantissa |= 1L << 52;
            exponent = exponentBits - 1075;
        }
        BigInteger numerator = mantissa * BigInteger.Pow(10, Math.Max(digits, 0));
        BigInteger denominator = BigInteger.Pow(10, Math.Max(-digits, 0));
        if (exponent >= 0)
        {
            numerator <<= exponent;
        }
        else
        {
            denominator <<= -exponent;
        }
        BigInteger whole = BigInteger.DivRem(numerator, denominator, out BigInteger remainder);
        int half = (remainder * 2).CompareTo(denominator);
        if (half > 0 || (half == 0 && !whole.IsEven))
        {
            whole += 1;
        }
        // convert the rounded decimal to the nearest representable double.
        string text = whole.ToString(CultureInfo.InvariantCulture) + "e" + (-digits).ToString(CultureInfo.InvariantCulture);
        double result = double.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture);
        return value < 0 ? -result : result;
    }

    /// <summary>
    /// preserves a trailing decimal for whole floats. the editor derives the step size from the displayed precision,
    /// so <c>2.0</c> advances to <c>2.1</c>.
    /// </summary>
    public static string FloatRepr(double value)
    {
        if (value == Math.Floor(value) && Math.Abs(value) < 1e16)
        {
            return (value == 0 && double.IsNegative(value) ? "-0" : ((long)value).ToString(CultureInfo.InvariantCulture)) + ".0";
        }
        return Repr(value);
    }

    /// <summary>
    /// formats exported numbers like plumgen 1, using integer notation for whole values and lowercase exponents for
    /// small fractions.
    /// </summary>
    public static string Repr(double value)
    {
        if (value == Math.Floor(value) && Math.Abs(value) < 1e16)
        {
            return ((long)value).ToString(CultureInfo.InvariantCulture);
        }
        // shortest text that reads back as the same number, with python's way of writing exponents: 1e-05 -> 1e-05
        string text = value.ToString("R", CultureInfo.InvariantCulture);
        int e = text.IndexOf('E');
        if (e < 0)
        {
            return text;
        }
        int exponent = int.Parse(text[(e + 1)..], CultureInfo.InvariantCulture);
        return $"{text[..e]}e{(exponent < 0 ? '-' : '+')}{Math.Abs(exponent):00}";
    }
}
