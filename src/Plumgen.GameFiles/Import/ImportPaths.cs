using System.Text.RegularExpressions;
using Plumgen.Core.Common;

namespace Plumgen.GameFiles.Import;

/// <summary>
/// how imported files are named: a biome's name comes from its file's path, and numbered biomes folders are merged.
/// </summary>
internal static partial class ImportPaths
{
    /// <summary>
    /// normalizes separators and numbered root folders relative to the import folder's parent. used to merge
    /// sub-biomes and derive biome names.
    /// </summary>
    public static string PathFromImportFolder(string importFolder, string file)
    {
        string parent = Path.GetDirectoryName(Path.GetFullPath(importFolder)) ?? "";
        string[] segments = Path.GetRelativePath(parent, file).Split(Path.DirectorySeparatorChar, '/', '\\');
        // the spawner format uses a fixed logical prefix, independent of the workspace layout.
        if (segments[0] == "Imports")
        {
            segments[0] = "_BIOMES Xmls Folder Goes Here";
        }
        return string.Join('/', segments.Select(MergeNumberedBiomesFolder));
    }

    /// <summary>
    /// derives the biome name from the relative file path by dropping the extension and title-casing each segment.
    /// </summary>
    public static string BiomeName(string importFolder, string file)
    {
        string path = PathFromImportFolder(importFolder, file);
        string insideImportFolder = path[(path.IndexOf('/') + 1)..];
        string withoutExtension = insideImportFolder[..^Path.GetExtension(insideImportFolder).Length];
        return string.Join('/', withoutExtension.Split('/').Where(part => part.Length > 0).Select(PythonText.Title));
    }

    /// <summary>normalizes numbered biomes and custombiomes roots so matching subpaths merge across mods.</summary>
    public static string MergeNumberedBiomesFolder(string folderName)
    {
        if (NumberedBiomesFolder().IsMatch(folderName))
        {
            return "BIOMES";
        }
        if (NumberedCustomBiomesFolder().IsMatch(folderName))
        {
            return "CUSTOMBIOMES";
        }
        return folderName;
    }

    [GeneratedRegex(@"^\d*BIOMES\d*$")]
    private static partial Regex NumberedBiomesFolder();

    [GeneratedRegex(@"^\d*CUSTOMBIOMES\d*$")]
    private static partial Regex NumberedCustomBiomesFolder();
}
