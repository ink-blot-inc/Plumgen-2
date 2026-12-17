using System.Globalization;
using System.Text.Json;
using Plumgen.Core.Validation;

namespace Plumgen.GameFiles.Settings;

/// <summary>stores only advanced validation settings that differ from their defaults.</summary>
public static class ValidationSettingsSetting
{
    private const string Key = "validate_params";

    public static ValidationSettings Read(UserSettings settings)
    {
        var values = new Dictionary<string, double>(StringComparer.Ordinal);
        if (settings.OtherSettings.TryGetValue(Key, out JsonElement saved) && saved.ValueKind == JsonValueKind.Object)
        {
            foreach (JsonProperty property in saved.EnumerateObject())
            {
                if (Number(property.Value) is { } number)
                {
                    values[property.Name] = number;
                }
            }
        }
        return new ValidationSettings(values);
    }

    /// <summary>
    /// copies changed validation settings into <paramref name="settings"/>. the caller saves the file.
    /// </summary>
    public static void Write(UserSettings settings, ValidationSettings validation)
    {
        using var stream = new MemoryStream();
        using (var json = new Utf8JsonWriter(stream))
        {
            json.WriteStartObject();
            foreach ((string key, double value) in validation.Changed)
            {
                json.WriteNumber(key, value);
            }
            json.WriteEndObject();
        }
        settings.OtherSettings[Key] = JsonDocument.Parse(stream.ToArray()).RootElement.Clone();
    }

    // accept numeric values, numeric strings and booleans using the legacy conversion rules.
    private static double? Number(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.Number => value.GetDouble(),
        JsonValueKind.String when double.TryParse(value.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed) => parsed,
        JsonValueKind.True => 1,
        JsonValueKind.False => 0,
        _ => null,
    };
}
