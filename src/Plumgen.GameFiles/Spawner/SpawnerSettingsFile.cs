using System.Text.Json;
using Plumgen.Core.Planets;

namespace Plumgen.GameFiles.Spawner;

/// <summary>
/// serializes <see cref="SpawnerSettings"/> using the same json layout as the bundled vanilla settings.
/// </summary>
/// <remarks>
/// the python format, key by key (and in this order):
/// <code>
/// "bfn_all_biome_files_weights":           [ { "Lush": [ { "&lt;sub-biome file&gt;": "1 Standard 0.5" }, ... ] }, ... ]
///                                          (each option: "weight sub-type purple-system-weight" in one text)
/// "bfn_all_tile_types":                    { "Cave 1": [ "&lt;objects file&gt;", ... ], ... }   ("name weight")
/// "bfn_all_valid_start_planets":           [ "Toxic", ... ]
/// "bfn_valid_purple_moon_biomes_planets":  [ "Lush", ... ]
/// "bfn_valid_giant_planet_biomes":         [ "Lush", ... ]
/// "all_biome_tile_types":                  [ { "Base 1": [ ... ], "Base2 1": [ ... ], "Filename": "&lt;sub-biome file&gt;" }, ... ]
/// </code>
/// </remarks>
public static class SpawnerSettingsFile
{
    private const string PlanetTypesKey = "bfn_all_biome_files_weights";
    private const string UniversalTileTypesKey = "bfn_all_tile_types";
    private const string StartPlanetsKey = "bfn_all_valid_start_planets";
    private const string PurpleMoonsKey = "bfn_valid_purple_moon_biomes_planets";
    private const string GiantPlanetsKey = "bfn_valid_giant_planet_biomes";
    private const string SubBiomesKey = "all_biome_tile_types";
    private const string SubBiomeFilenameKey = "Filename";

    public static SpawnerSettings Load(string path)
    {
        using FileStream file = File.OpenRead(path);
        return Read(file);
    }

    /// <summary>reads the settings from <paramref name="stream"/> (e.g. the vanilla ones built into plumgen).</summary>
    public static SpawnerSettings Read(Stream stream)
    {
        using JsonDocument document = JsonDocument.Parse(stream);
        JsonElement root = document.RootElement;
        var settings = new SpawnerSettings();

        foreach (JsonElement planetTypeObject in root.GetProperty(PlanetTypesKey).EnumerateArray())
        {
            JsonProperty planetTypeEntry = planetTypeObject.EnumerateObject().Single(); // { "lush": [...] }
            var planetType = new PlanetType(planetTypeEntry.Name);
            foreach (JsonElement optionObject in planetTypeEntry.Value.EnumerateArray())
            {
                JsonProperty option = optionObject.EnumerateObject().Single(); // { "<file>": "1 standard 0.5" }
                planetType.SubBiomeFiles.Add(ReadSubBiomeFileOption(option.Name, option.Value.GetString() ?? ""));
            }
            settings.PlanetTypes.Add(planetType);
        }

        foreach (JsonProperty row in root.GetProperty(UniversalTileTypesKey).EnumerateObject())
        {
            settings.UniversalTileTypes.Add(ReadTileTypeRow(row));
        }

        settings.ValidStartPlanets.AddRange(ReadTextList(root.GetProperty(StartPlanetsKey)));
        settings.ValidPurpleMoons.AddRange(ReadTextList(root.GetProperty(PurpleMoonsKey)));
        settings.ValidGiantPlanets.AddRange(ReadTextList(root.GetProperty(GiantPlanetsKey)));

        foreach (JsonElement subBiomeObject in root.GetProperty(SubBiomesKey).EnumerateArray())
        {
            var subBiome = new SubBiome(subBiomeObject.GetProperty(SubBiomeFilenameKey).GetString() ?? "");
            foreach (JsonProperty row in subBiomeObject.EnumerateObject().Where(p => p.Name != SubBiomeFilenameKey))
            {
                subBiome.TileTypes.Add(ReadTileTypeRow(row));
            }
            settings.SubBiomes.Add(subBiome);
        }
        return settings;
    }

    public static void Save(SpawnerSettings settings, string path)
    {
        PythonJson.WriteFile(path, json =>
        {
            json.WriteStartObject();

            json.WriteStartArray(PlanetTypesKey);
            foreach (PlanetType planetType in settings.PlanetTypes)
            {
                json.WriteStartObject();
                json.WriteStartArray(planetType.Name);
                foreach (SubBiomeFileOption option in planetType.SubBiomeFiles)
                {
                    json.WriteStartObject();
                    json.WriteString(option.Filename,
                        $"{NumberText.Format(option.Weight)} {option.SubType} {NumberText.Format(option.PurpleSystemWeight)}");
                    json.WriteEndObject();
                }
                json.WriteEndArray();
                json.WriteEndObject();
            }
            json.WriteEndArray();

            json.WriteStartObject(UniversalTileTypesKey);
            foreach (TileTypeRow row in settings.UniversalTileTypes)
            {
                WriteTileTypeRow(json, row);
            }
            json.WriteEndObject();

            WriteTextList(json, StartPlanetsKey, settings.ValidStartPlanets);
            WriteTextList(json, PurpleMoonsKey, settings.ValidPurpleMoons);
            WriteTextList(json, GiantPlanetsKey, settings.ValidGiantPlanets);

            json.WriteStartArray(SubBiomesKey);
            foreach (SubBiome subBiome in settings.SubBiomes)
            {
                json.WriteStartObject();
                foreach (TileTypeRow row in subBiome.TileTypes)
                {
                    WriteTileTypeRow(json, row);
                }
                json.WriteString(SubBiomeFilenameKey, subBiome.Filename); // preserve the original field order.
                json.WriteEndObject();
            }
            json.WriteEndArray();

            json.WriteEndObject();
        });
    }

    // "1 standard 0.5" = weight, sub-type, purple-system weight
    private static SubBiomeFileOption ReadSubBiomeFileOption(string filename, string text)
    {
        string[] parts = text.Split(' ');
        if (parts.Length != 3)
        {
            throw new FormatException($"Expected 'weight sub-type purple-weight' for {filename}, found '{text}'.");
        }
        return new SubBiomeFileOption(filename, NumberText.Parse(parts[0]), parts[1], NumberText.Parse(parts[2]));
    }

    // "base2 1": [ files ] = row name "base2", weight 1
    private static TileTypeRow ReadTileTypeRow(JsonProperty row)
    {
        int space = row.Name.LastIndexOf(' ');
        if (space < 0)
        {
            throw new FormatException($"Expected a tile type row like 'Base 1', found '{row.Name}'.");
        }
        var tileType = new TileTypeRow(row.Name[..space], NumberText.Parse(row.Name[(space + 1)..]));
        tileType.ObjectFiles.AddRange(ReadTextList(row.Value));
        return tileType;
    }

    private static void WriteTileTypeRow(Utf8JsonWriter json, TileTypeRow row) =>
        WriteTextList(json, $"{row.Name} {NumberText.Format(row.Weight)}", row.ObjectFiles);

    private static IEnumerable<string> ReadTextList(JsonElement array) =>
        array.EnumerateArray().Select(item => item.GetString() ?? "");

    private static void WriteTextList(Utf8JsonWriter json, string key, IEnumerable<string> values)
    {
        json.WriteStartArray(key);
        foreach (string value in values)
        {
            json.WriteStringValue(value);
        }
        json.WriteEndArray();
    }
}
