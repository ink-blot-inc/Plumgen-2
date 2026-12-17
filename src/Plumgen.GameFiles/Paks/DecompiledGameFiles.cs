using Plumgen.GameFiles.MbinCompiler;

namespace Plumgen.GameFiles.Paks;

/// <summary>indexes decompiled files by their original game paths and extracts missing entries on demand.</summary>
public sealed class DecompiledGameFiles
{
    private readonly GamePaks? _paks;
    private readonly IMbinCompiler? _mbinCompiler;
    private readonly IProgress<WorkProgress>? _progress;

    /// <summary>uses only the files already extracted into <paramref name="folder"/>.</summary>
    public DecompiledGameFiles(string folder)
    {
        Folder = folder;
    }

    /// <summary>more files can be extracted from <paramref name="paks"/> into <paramref name="folder"/>.</summary>
    public DecompiledGameFiles(string folder, GamePaks paks, IMbinCompiler mbinCompiler, IProgress<WorkProgress>? progress = null)
    {
        Folder = folder;
        _paks = paks;
        _mbinCompiler = mbinCompiler;
        _progress = progress;
    }

    public string Folder { get; }

    /// <summary>the game's .pak files, if more files can be extracted from them.</summary>
    public GamePaks? Paks => _paks;

    /// <summary>maps normalized archive paths to decompiled mxml or exml files.</summary>
    public Dictionary<string, string> Find()
    {
        var found = new Dictionary<string, string>(StringComparer.Ordinal);
        if (!Directory.Exists(Folder))
        {
            return found;
        }
        foreach (string file in Directory.EnumerateFiles(Folder, "*", SearchOption.AllDirectories))
        {
            string extension = Path.GetExtension(file).ToLowerInvariant();
            if (extension is ".mxml" or ".exml")
            {
                string relative = Path.GetRelativePath(Folder, file)[..^extension.Length];
                found[GamePaks.PakPath(relative) + ".mbin"] = file;
            }
        }
        return found;
    }

    /// <summary>
    /// decompiles matching archive entries in an empty staging folder so an external compiler cannot reprocess files
    /// already in the cache.
    /// </summary>
    public async Task ExtractAsync(IEnumerable<string> pakPaths, CancellationToken cancellation = default)
    {
        if (_paks is null || _mbinCompiler is null)
        {
            return;
        }
        string[] wanted = pakPaths.Where(_paks.Has).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
        if (wanted.Length == 0)
        {
            return;
        }
        string staging = Folder.TrimEnd('/', '\\') + $"_staging_{Guid.NewGuid():N}";
        try
        {
            _paks.Extract(wanted, staging, _progress);
            await _mbinCompiler.ConvertAsync([staging], _progress, cancellation).ConfigureAwait(false);
            int notDecompiled = wanted.Count(pakPath => !File.Exists(Path.Combine(staging, pakPath[..^".mbin".Length] + ".MXML")));
            if (notDecompiled > 0)
            {
                _progress?.Report(new WorkProgress(0, 0, $"{notDecompiled} files couldn't be decompiled (left out)"));
                Log.Warning($"{notDecompiled} of {wanted.Length} game files couldn't be decompiled. Details: {_mbinCompiler.LogFile}");
            }
            foreach (string file in Directory.EnumerateFiles(staging, "*", SearchOption.AllDirectories))
            {
                string target = Export.SafePaths.Inside(Folder, Path.GetRelativePath(staging, file));
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.Move(file, target, overwrite: true);
            }
        }
        finally
        {
            if (Directory.Exists(staging))
            {
                Directory.Delete(staging, recursive: true);
            }
        }
    }
}
