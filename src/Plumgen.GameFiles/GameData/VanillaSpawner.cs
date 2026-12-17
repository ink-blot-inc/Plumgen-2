using System.Text.Json;
using Plumgen.Core.Planets;
using Plumgen.GameFiles.Spawner;

namespace Plumgen.GameFiles.GameData;

/// <summary>loads the embedded planet settings used to restore vanilla assignments.</summary>
public static class VanillaSpawner
{
    private const string ResourceName = "default_bfn_and_biomes.json";

    /// <summary>a new copy of the vanilla settings (yours to change).</summary>
    public static SpawnerSettings Load()
    {
        using Stream stream = typeof(VanillaSpawner).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new IOException($"'{ResourceName}' isn't built into PLUMGEN.");
        try
        {
            return SpawnerSettingsFile.Read(stream);
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            throw new IOException($"PLUMGEN's built-in vanilla planet settings can't be read: {e.Message}", e);
        }
    }
}
