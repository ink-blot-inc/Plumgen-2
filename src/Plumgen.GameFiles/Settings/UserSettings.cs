using System.Text.Json;
using System.Text.Json.Serialization;

namespace Plumgen.GameFiles.Settings;

/// <summary>reads and writes user settings in a format compatible with plumgen 1.</summary>
public sealed class UserSettings
{
    /// <summary>placeholder for an unconfigured pcbanks path in older settings.</summary>
    public const string NoPcbanksFolder = "USER_MUST_SELECT_PCBANKS";

    /// <summary>legacy field preserved for older workspaces. plumgen does not check for updates.</summary>
    [JsonPropertyName("latest_plum_version")]
    public string LatestPlumgenVersion { get; set; } = "";

    /// <summary>preferred libmbin release. legacy executable settings fall back to the bundled library.</summary>
    [JsonPropertyName("latest_mbc_version")]
    public string MbinCompilerVersion { get; set; } = "";

    [JsonPropertyName("mbincompiler_sha256")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? MbinCompilerSha256 { get; set; }

    [JsonPropertyName("disable_mbincompiler_update_checks")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool DisableCompilerUpdateChecks { get; set; }

    /// <summary>the game's pcbanks folder (its .pak files), or <see cref="NoPcbanksFolder"/>.</summary>
    [JsonPropertyName("pcbanks_path")]
    public string PcbanksFolder { get; set; } = NoPcbanksFolder;

    [JsonIgnore]
    public bool HasPcbanksFolder => PcbanksFolder.Length > 0 && PcbanksFolder != NoPcbanksFolder &&
        !PcbanksFolder.Replace('\\', '/').StartsWith("//", StringComparison.Ordinal);

    /// <summary>preserve unrecognized settings when saving so other versions can still read them.</summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement> OtherSettings { get; set; } = [];

    /// <summary>
    /// use defaults for a missing file. if the json is invalid, disable automatic checks because the previous
    /// preference is unknown.
    /// </summary>
    public static UserSettings Load(string path)
    {
        if (!File.Exists(path))
        {
            Log.Info($"No settings file yet ({path}): using the defaults.");
            return new UserSettings();
        }

        try
        {
            string json = File.ReadAllText(path);
            UserSettings settings = JsonSerializer.Deserialize(json, UserSettingsJson.Default.UserSettings) ?? throw new JsonException("Empty settings.");
            settings.MbinCompilerVersion ??= "";
            settings.PcbanksFolder ??= NoPcbanksFolder;
            if (settings.MbinCompilerVersion.Length > 0 && !MbinCompiler.MbinCompilerUpdates.IsValidVersion(settings.MbinCompilerVersion))
            {
                Log.Warning("Ignored an invalid MBINCompiler version in settings.");
                settings.MbinCompilerVersion = "";
            }
            return settings;
        }
        catch (JsonException e)
        {
            string copy = Path.ChangeExtension(path, ".broken.json");
            File.Copy(path, copy, overwrite: true);
            Log.Warning($"Invalid settings. Automatic checks disabled. The old file was kept as {copy}.", e);
            return new UserSettings { DisableCompilerUpdateChecks = true };
        }
    }

    /// <summary>save through a temporary file to preserve the previous settings if a write fails.</summary>
    public void Save(string path)
    {
        string temporaryPath = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temporaryPath, JsonSerializer.Serialize(this, UserSettingsJson.Default.UserSettings));
            File.Move(temporaryPath, path, overwrite: true);
        }
        finally
        {
            File.Delete(temporaryPath);
        }
    }
}

/// <summary>generates the json serializer for <see cref="UserSettings"/> at build time.</summary>
[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(UserSettings))]
internal sealed partial class UserSettingsJson : JsonSerializerContext;
