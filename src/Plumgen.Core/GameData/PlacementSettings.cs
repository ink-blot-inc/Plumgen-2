using System.Globalization;

namespace Plumgen.Core.GameData;

/// <summary>spawn pattern and density parameters for one placement.</summary>
/// <param name="Name">the placement, e.g. "floraclump".</param>
/// <param name="CoverageType">how copies are spread, e.g. "<c>SmoothPatch</c>" or "<c>GridPatch</c>".</param>
/// <param name="PatchSize">how big one patch of copies is.</param>
/// <param name="RegionScale">how large the regions with (and without) patches are.</param>
public sealed record PlacementSettings(string Name, string CoverageType, double PatchSize, double RegionScale)
{
    /// <summary>formats the placement settings as one line per field.</summary>
    public string Describe() => string.Create(CultureInfo.InvariantCulture,
        $"Coverage type: {CoverageType}\nPatch size: {PatchSize}\nRegion scale: {RegionScale}");
}
