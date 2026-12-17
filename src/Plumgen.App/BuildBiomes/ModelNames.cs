using System.Text.RegularExpressions;
using Plumgen.Core.Common;

namespace Plumgen.App.BuildBiomes;

/// <summary>formats model paths for the prop and model lists.</summary>
public static partial class ModelNames
{
    /// <summary>formats a model as its parent folder and filename without the scene extension.</summary>
    public static string Short(string modelPath)
    {
        string[] parts = modelPath.Split('/', '\\');
        string model = parts[^1].Split('.')[0].ToUpperInvariant();
        if (parts.Length < 2 || parts[^2].Length == 0)
        {
            return model;
        }
        string folder = parts[^2];
        return $"{char.ToUpperInvariant(folder[0])}{folder[1..].ToLowerInvariant()} / {model}";
    }

    /// <summary>
    /// omits the common models / planets / biomes prefix to keep distinguishing names visible in narrow lists, e.g.
    /// barren / rocks / largerock.
    /// </summary>
    public static string ForList(string modelPath)
    {
        string path = CommonStart().Replace(SceneExtension().Replace(modelPath, ""), "");
        string[] parts = path.Split('/', '\\');
        return string.Join(" / ", parts[..^1].Select(PythonText.Title).Append(parts[^1].ToUpperInvariant()));
    }

    [GeneratedRegex(@"\.SCENE\.MBIN$")]
    private static partial Regex SceneExtension();

    [GeneratedRegex(@"^MODELS[/\\]PLANETS[/\\]BIOMES[/\\]", RegexOptions.IgnoreCase)]
    private static partial Regex CommonStart();
}
