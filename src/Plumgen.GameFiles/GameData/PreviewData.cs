using System.Text.Json;
using Plumgen.Core.Biomes;
using Plumgen.Core.Preview;

namespace Plumgen.GameFiles.GameData;

/// <summary>loads the embedded model sizes and vanilla biome statistics used by the preview.</summary>
public static class PreviewData
{
    private static readonly Lazy<PreviewReference> Loaded = new(Read);

    /// <summary>
    /// loads the preview baseline once. return empty reference data if the embedded resources cannot be read.
    /// </summary>
    public static PreviewReference Reference => Loaded.Value;

    private static PreviewReference Read()
    {
        try
        {
            using JsonDocument sizes = Open("model_sizes.json");
            using JsonDocument vanilla = Open("vanilla_biome_stats.json");
            return new PreviewReference(ReadSizes(sizes.RootElement.GetProperty("models")),
                ReadVanillaBiomes(vanilla.RootElement.GetProperty("biomes")),
                vanilla.RootElement.GetProperty("model_max").EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetDouble()));
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException or IOException)
        {
            Log.Error("Reading the Preview's built-in data failed.", e);
            return PreviewReference.Empty;
        }
    }

    private static JsonDocument Open(string name)
    {
        using Stream stream = typeof(PreviewData).Assembly.GetManifestResourceStream(name)
            ?? throw new IOException($"'{name}' isn't built into PLUMGEN.");
        return JsonDocument.Parse(stream);
    }

    private static Dictionary<string, ModelSize> ReadSizes(JsonElement models) =>
        models.EnumerateObject().ToDictionary(model => model.Name, model => new ModelSize(
            model.Value.GetProperty("w").GetDouble(), model.Value.GetProperty("h").GetDouble(),
            model.Value.GetProperty("tris").GetDouble(), model.Value.GetProperty("lights").GetDouble(),
            model.Value.GetProperty("emitters").GetDouble()));

    private static List<VanillaBiome> ReadVanillaBiomes(JsonElement biomes) =>
        biomes.EnumerateArray().Select(biome => new VanillaBiome(
            biome.GetProperty("name").GetString() ?? "",
            Enum.GetValues<PropCategory>().ToDictionary(category => category,
                category => biome.GetProperty("amounts").TryGetProperty(category.ToString(), out JsonElement amount) ? amount.GetDouble() : 0),
            biome.TryGetProperty("load", out JsonElement load) ? load.GetDouble() : null,
            biome.TryGetProperty("scale_gap", out JsonElement gap) ? gap.GetDouble() : null)).ToList();
}
