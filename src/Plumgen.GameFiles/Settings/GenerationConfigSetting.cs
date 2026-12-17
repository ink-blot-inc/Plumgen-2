using System.Globalization;
using System.Text.Json;
using Plumgen.Core.Biomes;
using Plumgen.Core.Generation;

namespace Plumgen.GameFiles.Settings;

/// <summary>
/// loads the density preset, custom slots and startup prompt from <c>user_settings.json</c>. use default values for
/// invalid entries.
/// </summary>
public static class GenerationConfigSetting
{
    private const string ConfigKey = "biome_gen_config";
    private const string ShowAtStartKey = "show_biome_gen_config_at_start";

    public static GenerationConfig Read(UserSettings settings)
    {
        var config = new GenerationConfig();
        if (settings.OtherSettings.TryGetValue(ConfigKey, out JsonElement saved) && saved.ValueKind == JsonValueKind.Object)
        {
            if (saved.TryGetProperty("custom_slots", out JsonElement custom) && custom.ValueKind == JsonValueKind.Object)
            {
                config.CustomSlots = ReadSlots(custom);
            }
            string? preset = saved.TryGetProperty("preset", out JsonElement name) && name.ValueKind == JsonValueKind.String ? name.GetString() : null;
            bool known = GenerationSettings.Presets.Any(p => p.Name == preset);
            // an older format saved the slots themselves: a preset if they equal one, else a custom density
            if (!known && preset != GenerationSettings.Custom && saved.TryGetProperty("slots", out JsonElement oldSlots) && oldSlots.ValueKind == JsonValueKind.Object)
            {
                Dictionary<PropCategory, List<GenerationSlot>> slots = ReadSlots(oldSlots);
                preset = GenerationSettings.MatchingPreset(slots);
                if (preset is null)
                {
                    config.CustomSlots = slots;
                    preset = GenerationSettings.Custom;
                }
                known = preset != GenerationSettings.Custom;
            }
            if (known || (preset == GenerationSettings.Custom && config.CustomSlots is not null))
            {
                config.Preset = preset!;
            }
        }
        if (settings.OtherSettings.TryGetValue(ShowAtStartKey, out JsonElement show))
        {
            config.ShowAtStart = show.ValueKind != JsonValueKind.False && show.ValueKind != JsonValueKind.Null;
        }
        return config;
    }

    /// <summary>puts <paramref name="config"/> into <paramref name="settings"/> (saving the file is the caller's job).</summary>
    public static void Write(UserSettings settings, GenerationConfig config)
    {
        using var stream = new MemoryStream();
        using (var json = new Utf8JsonWriter(stream))
        {
            json.WriteStartObject();
            json.WriteString("preset", config.Preset);
            json.WritePropertyName("custom_slots");
            if (config.CustomSlots is null)
            {
                json.WriteNullValue();
            }
            else
            {
                json.WriteStartObject();
                foreach (PropCategory category in Enum.GetValues<PropCategory>())
                {
                    json.WriteStartArray(category.ToString());
                    foreach (GenerationSlot slot in config.CustomSlots.GetValueOrDefault(category, []))
                    {
                        json.WriteStartObject();
                        json.WriteNumber("chance", slot.Chance);
                        json.WriteBoolean("match", slot.Match);
                        json.WriteBoolean("ruins", slot.Ruins);
                        json.WriteEndObject();
                    }
                    json.WriteEndArray();
                }
                json.WriteEndObject();
            }
            json.WriteEndObject();
        }
        settings.OtherSettings[ConfigKey] = JsonDocument.Parse(stream.ToArray()).RootElement.Clone();
        settings.OtherSettings[ShowAtStartKey] = JsonDocument.Parse(config.ShowAtStart ? "true" : "false").RootElement.Clone();
        settings.OtherSettings.Remove("ask_biome_gen_config"); // retained for compatibility with older settings.
    }

    // validate each category and cap it at 12 slots.
    private static Dictionary<PropCategory, List<GenerationSlot>> ReadSlots(JsonElement lists)
    {
        var slots = new Dictionary<PropCategory, List<GenerationSlot>>();
        foreach (PropCategory category in Enum.GetValues<PropCategory>())
        {
            var list = new List<GenerationSlot>();
            if (lists.TryGetProperty(category.ToString(), out JsonElement items) && items.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement item in items.EnumerateArray().Take(GenerationSettings.MaxSlots))
                {
                    if (item.ValueKind == JsonValueKind.Object)
                    {
                        list.Add(new GenerationSlot(Chance(item), Flag(item, "match", true), Flag(item, "ruins", false)));
                    }
                }
            }
            slots[category] = list;
        }
        return slots;
    }

    private static int Chance(JsonElement item)
    {
        if (!item.TryGetProperty("chance", out JsonElement value))
        {
            return 100;
        }
        double? number = value.ValueKind switch
        {
            JsonValueKind.Number => value.GetDouble(),
            JsonValueKind.String when double.TryParse(value.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed) => parsed,
            _ => null,
        };
        return number is { } n && double.IsFinite(n) ? Math.Clamp((int)n, 0, 100) : 100;
    }

    // python's bool(value): false for false, 0, "", null, [] and {}
    private static bool Flag(JsonElement item, string name, bool missing) =>
        !item.TryGetProperty(name, out JsonElement value) ? missing : value.ValueKind switch
        {
            JsonValueKind.False or JsonValueKind.Null => false,
            JsonValueKind.Number => value.GetDouble() != 0,
            JsonValueKind.String => value.GetString()!.Length > 0,
            JsonValueKind.Array => value.GetArrayLength() > 0,
            JsonValueKind.Object => value.EnumerateObject().Any(),
            _ => true,
        };
}
