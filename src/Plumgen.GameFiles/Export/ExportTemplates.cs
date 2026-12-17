using System.Collections.Concurrent;
using System.Security;
using System.Text;
using System.Text.RegularExpressions;

namespace Plumgen.GameFiles.Export;

/// <summary>embedded xml templates with named placeholders inherited from plumgen 1.</summary>
public static partial class ExportTemplates
{
    private static readonly ConcurrentDictionary<string, string> Loaded = new(StringComparer.Ordinal);

    /// <summary>template contents before placeholder substitution.</summary>
    public static string Text(string name) => Loaded.GetOrAdd(name, Read);

    /// <summary>escapes <paramref name="values"/> as text and inserts <paramref name="xml"/> as markup.</summary>
    public static string Fill(string name, IReadOnlyDictionary<string, string> values, IReadOnlyDictionary<string, string>? xml = null) =>
        Placeholder().Replace(Text(name), match =>
        {
            string key = match.Groups[1].Value;
            if (xml is not null && xml.TryGetValue(key, out string? piece))
            {
                return piece;
            }
            return values.TryGetValue(key, out string? value)
                ? SecurityElement.Escape(value)
                : throw new KeyNotFoundException($"The export template '{name}' needs a value for '{{{key}}}'.");
        });

    [GeneratedRegex(@"\{([A-Za-z_0-9]+)\}")]
    private static partial Regex Placeholder();

    private static string Read(string name)
    {
        using Stream stream = typeof(ExportTemplates).Assembly.GetManifestResourceStream($"ExportTemplates.{name}.xml")
            ?? throw new IOException($"The export template '{name}' isn't built into PLUMGEN.");
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return reader.ReadToEnd();
    }
}
