using System.Text.RegularExpressions;

namespace Plumgen.GameFiles.Paks;

/// <summary>selects archive entries by filename pattern or folder path.</summary>
public static class PakSelection
{
    /// <summary>
    /// matches <paramref name="patterns"/> case-insensitively. an asterisk matches any sequence and a question mark
    /// matches one character.
    /// </summary>
    public static IReadOnlyList<string> Matching(IEnumerable<string> names, IEnumerable<string> patterns)
    {
        Regex[] regexes = patterns.Select(ToRegex).ToArray();
        return names.Where(name => regexes.Any(regex => regex.IsMatch(name))).ToList();
    }

    /// <summary>matches any of the supplied folder paths after normalizing separators and case.</summary>
    public static IReadOnlyList<string> InFolders(IEnumerable<string> names, IEnumerable<string> folders)
    {
        string[] parts = folders.Select(folder => folder.Replace('\\', '/').ToLowerInvariant()).ToArray();
        return names.Where(name => parts.Any(part => name.ToLowerInvariant().Contains(part, StringComparison.Ordinal))).ToList();
    }

    private static Regex ToRegex(string pattern) =>
        new("^" + string.Concat(pattern.Select(c => c switch
        {
            '*' => ".*",
            '?' => ".",
            _ => Regex.Escape(c.ToString()),
        })) + "$", RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.CultureInvariant);
}
