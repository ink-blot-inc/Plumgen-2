using Plumgen.Core.Biomes;
using Plumgen.Core.Preview;

namespace Plumgen.App.BuildBiomes;

/// <summary>displays a biome's name, prop count and performance rating.</summary>
/// <param name="isDimmed">true for the selected biome while a search hides the others but it doesn't match.</param>
/// <param name="rate">the biome's rating level, or null when 'colour biomes' is off.</param>
public sealed class BiomeRow(Biome biome, bool isDimmed, Func<Biome, RatingLevel?> rate) : ViewModelBase
{
    public Biome Biome { get; } = biome;

    public bool IsDimmed { get; } = isDimmed;

    public string Name => Biome.Name;

    public string PropCountText => Biome.AllProps.Count() is 1 ? "1 prop" : $"{Biome.AllProps.Count()} props";

    /// <summary>performance rating, or null when biome colouring is off.</summary>
    public RatingLevel? Level { get; private set; } = rate(biome);

    // each rating maps to a style class. unrated rows use the default colours.
    public bool IsHeavy => Level == RatingLevel.Heavy;

    public bool IsHigh => Level == RatingLevel.High;

    public bool HasWarnings => Level == RatingLevel.Warnings;

    public bool IsLight => Level == RatingLevel.Light;

    public bool IsVeryLight => Level == RatingLevel.VeryLight;

    /// <summary>refreshes the displayed name, prop count and rating.</summary>
    public void Refresh()
    {
        Level = rate(Biome);
        OnPropertyChanged(nameof(Name));
        OnPropertyChanged(nameof(PropCountText));
        OnPropertyChanged(nameof(Level));
        foreach (string name in new[] { nameof(IsHeavy), nameof(IsHigh), nameof(HasWarnings), nameof(IsLight), nameof(IsVeryLight) })
        {
            OnPropertyChanged(name);
        }
    }
}
