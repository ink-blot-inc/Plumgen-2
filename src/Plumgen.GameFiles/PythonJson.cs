using System.Text.Encodings.Web;
using System.Text.Json;

namespace Plumgen.GameFiles;

/// <summary>
/// matches plumgen 1 json formatting for byte-level comparisons. use four spaces, line feeds and no trailing newline.
/// </summary>
public static class PythonJson
{
    private static readonly JsonWriterOptions WriterOptions = new()
    {
        Indented = true,
        IndentSize = 4,
        NewLine = "\n",
        // preserve literal punctuation in local json files.
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>
    /// write to a temporary file before replacing the destination so interrupted writes preserve the previous version.
    /// </summary>
    public static void WriteFile(string path, Action<Utf8JsonWriter> write)
    {
        string temporaryPath = path + ".tmp";
        using (FileStream stream = File.Create(temporaryPath))
        using (var writer = new Utf8JsonWriter(stream, WriterOptions))
        {
            write(writer);
        }
        File.Move(temporaryPath, path, overwrite: true);
    }

    /// <summary>converts older numeric and boolean json fields to the text used by current presets.</summary>
    public static string AsText(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.String => value.GetString() ?? "",
        JsonValueKind.Number => value.GetRawText(),
        JsonValueKind.True => "TRUE",
        JsonValueKind.False => "FALSE",
        JsonValueKind.Null => "",
        _ => throw new FormatException($"Expected a text value, found {value.ValueKind}: {value.GetRawText()}"),
    };
}
