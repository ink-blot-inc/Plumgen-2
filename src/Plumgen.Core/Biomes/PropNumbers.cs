namespace Plumgen.Core.Biomes;

/// <summary>
/// rounds prop values at assignment to <see cref="Decimals"/> decimal places so the editor and exporter agree.
/// preserve values that would round to zero because zero can disable a setting.
/// </summary>
public static class PropNumbers
{
    public const int Decimals = 5;

    public static double Round(double value)
    {
        if (value == 0 || !double.IsFinite(value))
        {
            return value;
        }
        double rounded = Math.Round(value, Decimals, MidpointRounding.AwayFromZero);
        return rounded == 0 ? value : rounded;
    }
}
