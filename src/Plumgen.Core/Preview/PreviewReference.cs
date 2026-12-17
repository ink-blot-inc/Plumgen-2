using System.Text.RegularExpressions;
using Plumgen.Core.Biomes;

namespace Plumgen.Core.Preview;

/// <summary>model dimensions and rendering cost at unit scale.</summary>
/// <param name="Width">metres.</param>
/// <param name="Height">metres.</param>
/// <param name="Triangles">triangles of its most detailed version.</param>
/// <param name="Lights">lights in it (e.g. a volcano has 3).</param>
/// <param name="Emitters">particle emitters in it.</param>
public sealed record ModelSize(double Width, double Height, double Triangles, double Lights, double Emitters);

/// <summary>reference biome used on a vanilla base tile.</summary>
/// <param name="Name">e.g. "lush/lushobjectsfull".</param>
/// <param name="Amounts">per list: the sum of each prop's flat density multiplied by coverage.</param>
/// <param name="Load">rough drawing load (see <see cref="BiomePerformance.Load"/>), if known.</param>
/// <param name="ScaleGap">the biggest jump in prop height with nothing between (see <see cref="BiomePerformance.ScaleGap"/>), if known.</param>
public sealed record VanillaBiome(string Name, IReadOnlyDictionary<PropCategory, double> Amounts, double? Load, double? ScaleGap);

/// <summary>model sizes and vanilla biome statistics used as the preview baseline.</summary>
public sealed partial class PreviewReference(
    IReadOnlyDictionary<string, ModelSize> modelSizes,
    IReadOnlyList<VanillaBiome> vanillaBiomes,
    IReadOnlyDictionary<string, double> vanillaMaxDensity)
{
    /// <summary>no data (e.g. the files are missing): unknown models get their list's usual size.</summary>
    public static PreviewReference Empty { get; } = new(new Dictionary<string, ModelSize>(), [], new Dictionary<string, double>());

    public IReadOnlyList<VanillaBiome> VanillaBiomes { get; } = vanillaBiomes;

    /// <summary>the model's size, or null if unknown (e.g. a custom model).</summary>
    public ModelSize? SizeOf(string modelPath) => modelSizes.GetValueOrDefault(ModelKey(modelPath));

    /// <summary>highest flat density recorded for this model, or null if it has no vanilla examples.</summary>
    public double? VanillaMaxDensity(string modelPath) =>
        vanillaMaxDensity.TryGetValue(ModelKey(modelPath), out double max) ? max : null;

    /// <summary>normalizes model paths to a common key across case, slash direction and scene extensions.</summary>
    public static string ModelKey(string modelPath) =>
        SceneExtension().Replace(modelPath.Replace('\\', '/').ToUpperInvariant(), "");

    [GeneratedRegex(@"\.SCENE(\.(MBIN|MXML|EXML))?$")]
    private static partial Regex SceneExtension();
}
