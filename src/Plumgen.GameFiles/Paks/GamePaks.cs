namespace Plumgen.GameFiles.Paks;

/// <summary>
/// indexes all archives in the game's pcbanks folder because updates can move files between archives. normalize paths
/// to lowercase with forward slashes and read file contents on demand.
/// </summary>
public sealed class GamePaks
{
    // pak path -> (the .pak file, the file's name as stored in it)
    private readonly Dictionary<string, (string Pak, string StoredName)> _files = new(StringComparer.Ordinal);
    private readonly List<string> _skipped = [];

    private GamePaks()
    {
    }

    /// <summary>reads the list of files of every .pak in <paramref name="pcbanksFolder"/>.</summary>
    /// <exception cref="DirectoryNotFoundException">the folder doesn't exist.</exception>
    public static GamePaks Read(string pcbanksFolder, IProgress<WorkProgress>? progress = null)
    {
        var paks = new GamePaks();
        string[] pakFiles = Directory.EnumerateFiles(pcbanksFolder)
            .Where(path => path.EndsWith(".pak", StringComparison.OrdinalIgnoreCase))
            .Order(StringComparer.Ordinal)
            .ToArray();
        for (int i = 0; i < pakFiles.Length; i++)
        {
            string name = Path.GetFileName(pakFiles[i]);
            progress?.Report(new WorkProgress(i + 1, pakFiles.Length, $"Reading the list of files in {name}"));
            try
            {
                using HgPakFile pak = HgPakFile.Open(pakFiles[i]);
                foreach (string stored in pak.FileNames)
                {
                    paks._files.TryAdd(PakPath(stored), (pakFiles[i], stored)); // in two paks: the first counts
                }
            }
            catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException)
            {
                // skip unreadable archives. report missing files after checking all sources.
                paks._skipped.Add($"{name}: {e.Message}");
                Log.Warning($"Skipped {pakFiles[i]}: {e.Message}");
            }
        }
        return paks;
    }

    /// <summary>converts a game path to a lowercase archive key with forward slashes.</summary>
    public static string PakPath(string gamePath) => gamePath.Replace('\\', '/').ToLowerInvariant();

    /// <summary>every file in the paks, as pak paths.</summary>
    public IReadOnlyCollection<string> PakPaths => _files.Keys;

    /// <summary>the paks that couldn't be read, and why.</summary>
    public IReadOnlyList<string> Skipped => _skipped;

    public bool Has(string pakPath) => _files.ContainsKey(pakPath);

    /// <summary>
    /// extracts the files (pak paths; ones the paks don't have are skipped) into <paramref name="folder"/>, under their
    /// pak path. returns how many were extracted.
    /// </summary>
    public int Extract(IEnumerable<string> pakPaths, string folder, IProgress<WorkProgress>? progress = null)
    {
        int extracted = 0;
        var perPak = pakPaths.Distinct(StringComparer.Ordinal).Where(Has).GroupBy(path => _files[path].Pak).ToList();
        foreach (var group in perPak)
        {
            progress?.Report(new WorkProgress(0, 0, $"Extracting {group.Count()} files from {Path.GetFileName(group.Key)}"));
            using HgPakFile pak = HgPakFile.Open(group.Key);
            foreach (string pakPath in group)
            {
                string target = Export.SafePaths.Inside(folder, pakPath); // names from the archive: stay inside the folder
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.WriteAllBytes(target, pak.ReadFile(_files[pakPath].StoredName));
                extracted++;
            }
        }
        return extracted;
    }
}
