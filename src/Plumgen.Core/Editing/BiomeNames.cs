using System.Text.RegularExpressions;

namespace Plumgen.Core.Editing;

/// <summary>validates biome names as unique relative output paths.</summary>
public static partial class BiomeNames
{
    /// <summary>
    /// trims <paramref name="typed"/> and retains only letters, digits, spaces, underscores, hyphens and path
    /// separators.
    /// </summary>
    public static string Clean(string typed) => NotAllowed().Replace(typed.Trim(), "");

    /// <summary>
    /// sanitizes preset names before using them as relative export paths. removes root separators, traversal segments
    /// and invalid windows filename characters.
    /// </summary>
    public static string MakeSafe(string name)
    {
        bool risky = name.Split('/', '\\').Any(part => part is "." or "..")
            || name.StartsWith('/') || name.StartsWith('\\')
            || name.Any(c => c < ' ' || "<>:\"|?*".Contains(c));
        if (!risky)
        {
            return name;
        }
        // each part cleaned on its own; "." / ".." / empty parts dropped: "../../x/evil" -> "x/evil"
        string cleaned = string.Join('/', name.Split('/', '\\').Select(Clean).Where(part => part.Length > 0 && part.Trim('.').Length > 0));
        return cleaned.Length > 0 ? cleaned : "Biomes/Preset";
    }

    /// <summary>
    /// a name for a copy of <paramref name="name"/> that no biome has yet: "x_copy", else "x_copy_1", "x_copy_2", ...
    /// </summary>
    public static string CopyName(string name, IEnumerable<string> usedNames)
    {
        var used = usedNames.ToHashSet(StringComparer.Ordinal);
        string copy = $"{name}_Copy";
        for (int number = 1; used.Contains(copy); number++)
        {
            copy = $"{name}_Copy_{number}";
        }
        return copy;
    }

    [GeneratedRegex(@"[^a-zA-Z0-9_\-/\\ ]")]
    private static partial Regex NotAllowed();
}
