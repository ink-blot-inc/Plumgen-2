namespace Plumgen.GameFiles.Export;

/// <summary>
/// restricts paths derived from mods and presets to the export directory. biome names can contain subfolders and must
/// be checked for traversal before writing.
/// </summary>
public static class SafePaths
{
    /// <summary>
    /// <paramref name="relativePath"/> inside <paramref name="folder"/>, as a full path.
    /// </summary>
    /// <exception cref="InvalidDataException">the path would end up outside <paramref name="folder"/> (e.g. "..").</exception>
    public static string Inside(string folder, string relativePath)
    {
        string[] parts = ValidateRelative(relativePath);
        string full = Path.GetFullPath(folder);
        RejectLink(full);
        foreach (string part in parts)
        {
            full = Path.Combine(full, part);
            RejectLink(full);
        }
        return full;
    }

    internal static string[] ValidateRelative(string relativePath)
    {
        string[] parts = relativePath.Split('/', '\\');
        if (parts.Any(part => part.Length == 0 || part.EndsWith(' ') || part.EndsWith('.')
                || part.Any(c => char.IsControl(c) || c is ':' or '<' or '>' or '"' or '|' or '?' or '*')
                || ExportChecks.WindowsDeviceName().IsMatch(part)))
        {
            throw new InvalidDataException($"'{relativePath}' contains an invalid name or points outside the mod's folder. Check the name in step 1.");
        }

        return parts;
    }

    internal static void RejectLink(string path)
    {
        try
        {
            FileAttributes attributes = File.GetAttributes(path);
            if (attributes.HasFlag(FileAttributes.ReparsePoint) &&
                (attributes.HasFlag(FileAttributes.Directory) ? new DirectoryInfo(path).LinkTarget : new FileInfo(path).LinkTarget) is not null)
            {
                throw new InvalidDataException("A link could lead outside the destination. Choose a folder without links.");
            }
        }
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException)
        {
            // new export folders and files do not exist yet.
        }
    }
}
