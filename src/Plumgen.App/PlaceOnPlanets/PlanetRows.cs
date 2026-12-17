using Avalonia.Data.Converters;
using CommunityToolkit.Mvvm.ComponentModel;
using Plumgen.Core.Biomes;
using Plumgen.Core.Common;
using Plumgen.Core.Planets;

namespace Plumgen.App.PlaceOnPlanets;

/// <summary>a biome in 'your biomes' (several can be selected).</summary>
public sealed partial class BiomeChoice(Biome biome) : ViewModelBase
{
    public Biome Biome { get; } = biome;

    public string Name => Biome.Name;

    public bool IsUnplaced { get; init; }

    [ObservableProperty]
    public partial bool IsSelected { get; set; }
}

/// <summary>a planet type's sub-biome file in 'sub-biome tile types', e.g. "barrencoral".</summary>
public sealed class SubBiomeChoice(SubBiome subBiome)
{
    public SubBiome SubBiome { get; } = subBiome;

    public string ShortName { get; } = SpawnerEdits.ShortName(subBiome.Filename);

    /// <summary>"biomes / barren / barrencoralbiome".</summary>
    public string DisplayPath { get; } = SpawnerEdits.DisplayPath(subBiome.Filename);
}

/// <summary>tile type, assignment count and preview of assigned biome files.</summary>
public sealed class TileTypeChoice(TileTypeRow row)
{
    public TileTypeRow Row { get; } = row;

    /// <summary>display label and weight, e.g. "base 1" or "cave2 0.5".</summary>
    public string Label { get; } = $"{row.Name} {PythonText.FormatG(row.Weight)}";

    public string CountText { get; } = row.ObjectFiles.Count == 1 ? "1 file" : $"{row.ObjectFiles.Count} files";

    /// <summary>the first biomes in it, e.g. "w001_lush, w002_flats, ..." (empty: "(empty)").</summary>
    public string Preview { get; } = row.ObjectFiles.Count == 0 ? "(empty)"
        : string.Join(", ", row.ObjectFiles.Take(PreviewCount).Select(BiomeFileText.Name)) + (row.ObjectFiles.Count > PreviewCount ? ", ..." : "");

    /// <summary>every biome in it, one per line (the preview's tooltip).</summary>
    public string AllFiles { get; } = row.ObjectFiles.Count == 0 ? "No biomes yet"
        : string.Join("\n", row.ObjectFiles.Take(40).Select(BiomeFileText.Short)) + (row.ObjectFiles.Count > 40 ? $"\n...and {row.ObjectFiles.Count - 40} more" : "");

    private const int PreviewCount = 8;
}

/// <summary>shortens biome paths for display by removing the common biomes prefix and file extension.</summary>
public static class BiomeFileText
{
    private const string CommonStart = "METADATA/SIMULATION/SOLARSYSTEM/BIOMES/";

    public static string Short(string file)
    {
        string path = file.Replace('\\', '/');
        if (path.StartsWith(CommonStart, StringComparison.OrdinalIgnoreCase))
        {
            path = path[CommonStart.Length..];
        }
        foreach (string extension in new[] { ".MBIN", ".MXML", ".EXML" })
        {
            if (path.EndsWith(extension, StringComparison.OrdinalIgnoreCase))
            {
                return path[..^extension.Length];
            }
        }
        return path;
    }

    /// <summary>filename without the directory or extension.</summary>
    public static string Name(string file) => Short(file)[(Short(file).LastIndexOf('/') + 1)..];

    /// <summary>for the lists: <see cref="Short"/>.</summary>
    public static FuncValueConverter<string?, string> ShortConverter { get; } = new(file => file is null ? "" : Short(file));

    /// <summary>for the lists: <see cref="Name"/>.</summary>
    public static FuncValueConverter<string?, string> NameConverter { get; } = new(file => file is null ? "" : Name(file));
}

/// <summary>one sub-biome file of a planet type in 'biome files list + weights'.</summary>
public sealed class WeightChoice(int index, SubBiomeFileOption option)
{
    public int Index { get; } = index;

    public SubBiomeFileOption Option { get; } = option;

    public string Weight { get; } = PythonText.FormatG(option.Weight);

    public string PurpleWeight { get; } = PythonText.FormatG(option.PurpleSystemWeight);
}
