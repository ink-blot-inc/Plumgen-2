using System.Text.Json;
using Plumgen.Core.Biomes;
using Plumgen.Core.Common;
using Plumgen.Core.Editing;

namespace Plumgen.GameFiles.Presets;

/// <summary>reads and writes individual json biome presets compatible with plumgen 1.</summary>
/// <remarks>
/// the format (keys and their order as the python app writes them):
/// <code>
/// {
///     "filename": "Biomes/Barren/Barrenobjectsfull",
///     "all_distant_obj_lists": [ prop, prop, ... ],
///     "all_landmarks_lists": [ ... ],
///     "all_objects_lists": [ ... ],
///     "all_detail_obj_lists": [ ... ]
/// }
/// </code>
/// where each prop is a list of 25 text values (see <see cref="PropValueList"/>) followed by a list of its
/// suggestions, each also a list of 25 values. older presets have 20 values per prop and are upgraded when read.
/// </remarks>
public static class BiomePresetFile
{
    private const string NameKey = "filename";

    // the json key of each prop list
    private static readonly (PropCategory Category, string Key)[] Lists =
    [
        (PropCategory.DistantObjects, "all_distant_obj_lists"),
        (PropCategory.Landmarks, "all_landmarks_lists"),
        (PropCategory.Objects, "all_objects_lists"),
        (PropCategory.DetailObjects, "all_detail_obj_lists"),
    ];

    public static Biome Load(string path)
    {
        using JsonDocument document = JsonDocument.Parse(File.ReadAllBytes(path));
        JsonElement root = document.RootElement;

        // presets are shared online: a name that could write outside the mod's folder when exported is cleaned
        var biome = new Biome(BiomeNames.MakeSafe(root.GetProperty(NameKey).GetString() ?? ""));
        foreach ((PropCategory category, string key) in Lists)
        {
            foreach (JsonElement prop in root.GetProperty(key).EnumerateArray())
            {
                biome.PropsIn(category).Add(ReadProp(prop));
            }
        }
        return biome;
    }

    public static void Save(Biome biome, string path)
    {
        PythonJson.WriteFile(path, json =>
        {
            json.WriteStartObject();
            json.WriteString(NameKey, biome.Name);
            foreach ((PropCategory category, string key) in Lists)
            {
                json.WriteStartArray(key);
                foreach (Prop prop in biome.PropsIn(category))
                {
                    WriteProp(json, prop);
                }
                json.WriteEndArray();
            }
            json.WriteEndObject();
        });
    }

    // [ "instanced", "models/...", ..., "landmarks", [ [suggestion values], [suggestion values], ... ] ]
    private static Prop ReadProp(JsonElement prop)
    {
        var values = new List<string>();
        var suggestions = new List<Prop>();
        foreach (JsonElement item in prop.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.Array)
            {
                // the suggestions: each one a list of values, without suggestions of its own
                suggestions.AddRange(item.EnumerateArray().Select(suggestion => ReadProp(suggestion)));
            }
            else
            {
                values.Add(PythonJson.AsText(item));
            }
        }
        return PropValueList.ToProp(PropValueList.UpgradeOldLayout(values), new ValueList<Prop>(suggestions));
    }

    private static void WriteProp(Utf8JsonWriter json, Prop prop)
    {
        json.WriteStartArray();
        foreach (string value in PropValueList.ToValues(prop))
        {
            json.WriteStringValue(value);
        }
        json.WriteStartArray();
        foreach (Prop suggestion in prop.Suggestions)
        {
            json.WriteStartArray();
            foreach (string value in PropValueList.ToValues(suggestion))
            {
                json.WriteStringValue(value);
            }
            json.WriteEndArray();
        }
        json.WriteEndArray();
        json.WriteEndArray();
    }
}
