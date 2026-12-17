using Plumgen.GameFiles.Export;
using Plumgen.GameFiles.Paks;

namespace Plumgen.GameFiles.Import;

/// <summary>one directory's direct files. subtrees can be checked together without ever reading a file twice.</summary>
public sealed class ImportDirectory
{
    internal ImportDirectory(string path, string? root, string? archive, bool recommended)
    {
        Path = path;
        Root = root;
        Archive = archive;
        Selected = Recommended = recommended;
    }

    public string Path { get; }
    public bool Recommended { get; }
    public bool Selected { get; set; }
    public int Count => Files.Count;
    public string? Root { get; }
    internal string? Archive { get; }
    internal List<ImportEntry> Files { get; } = [];
}

internal sealed record ImportEntry(string File, string? ArchiveEntry, string Relative);

/// <summary>one top-level folder or pak, even when it includes several biome trees.</summary>
public sealed class ImportMod
{
    private readonly Dictionary<string, ImportDirectory> _folders = new(StringComparer.OrdinalIgnoreCase);

    internal ImportMod(string name, bool direct)
    {
        Name = name;
        Direct = direct;
    }

    public string Name { get; internal set; }
    public bool Direct { get; }
    internal bool IsLoose { get; init; }
    public string? Problem { get; internal set; }
    public IReadOnlyCollection<ImportDirectory> Folders => _folders.Values;
    public bool HasBiomes => Folders.Any(d => d.Recommended);
    public int SelectedCount => Folders.Where(d => d.Selected).Sum(d => d.Count);

    internal void Add(string file, string? entry, string path)
    {
        if (path.Length > 1024 || path.Count(c => c == '/') > 32)
        {
            throw new InvalidDataException("The folder structure is too deep.");
        }
        // validate the entire archive path before removing any wrapper, including the part before biomes.
        string[] parts = SafePaths.ValidateRelative(path);
        string folder = string.Join('/', parts, 0, parts.Length - 1);
        if (!_folders.TryGetValue(folder, out var directory))
        {
            int rootIndex = Array.FindIndex(parts, 0, parts.Length - 1, ImportPlan.IsBiomeFolder);
            string? root = rootIndex < 0 ? null : string.Join('/', parts, 0, rootIndex + 1);
            // exclude model folders that contain a biome path but supply only meshes.
            bool metadata = rootIndex >= 3 &&
                parts[rootIndex - 3].Equals("METADATA", StringComparison.OrdinalIgnoreCase) &&
                parts[rootIndex - 2].Equals("SIMULATION", StringComparison.OrdinalIgnoreCase) &&
                parts[rootIndex - 1].Equals("SOLARSYSTEM", StringComparison.OrdinalIgnoreCase);
            bool suggested = root is not null && (metadata || !parts.Take(rootIndex).Prepend(Name).Any(part =>
                part.ToUpperInvariant() is "MODELS" or "CUSTOMMODELS" or "TEXTURES"));
            directory = new ImportDirectory(folder, root, entry is null ? null : file, suggested);
            _folders.Add(folder, directory);
        }
        // the displayed path for a nested pak includes the archive name. never export that name as a folder.
        string relative = directory.Root is { } prefix ? path[(prefix.Length + 1)..] : entry?.Replace('\\', '/') ?? path;
        directory.Files.Add(new ImportEntry(file, entry, relative));
    }
}

/// <summary>read only names and pak indexes until the user approves the selection.</summary>
public sealed class ImportPlan
{
    private readonly List<ImportMod> _mods = [];
    internal string Folder { get; }
    public IReadOnlyList<ImportMod> Mods => _mods;
    public bool NeedsReview => Mods.Any(m => !m.Direct || m.Problem is not null ||
        m.Folders.Any(d => !d.Recommended || d.Root != m.Name));
    public int SelectedCount => Mods.Sum(m => m.SelectedCount);
    public const int MaxSelectedFiles = 100_000;

    private ImportPlan(string folder) => Folder = folder;

    internal static bool IsBiomeFolder(string name) => ImportPaths.MergeNumberedBiomesFolder(name.ToUpperInvariant()) == "BIOMES";

    public static ImportPlan Scan(string folder, CancellationToken cancellation = default)
    {
        var plan = new ImportPlan(Path.GetFullPath(folder));
        SafePaths.RejectLink(plan.Folder);
        if (!Directory.Exists(plan.Folder))
        {
            return plan;
        }

        var options = new EnumerationOptions { AttributesToSkip = FileAttributes.ReparsePoint, IgnoreInaccessible = false };
        var nested = new EnumerationOptions { AttributesToSkip = FileAttributes.ReparsePoint, IgnoreInaccessible = false, RecurseSubdirectories = true };
        var loose = new ImportMod("Loose files in Imports", false) { IsLoose = true };
        // allow review of larger mods so users can deselect unrelated folders.
        const int maxEntries = 2 * MaxSelectedFiles;
        const string tooMany = "Too many files to review. Move some mods out of Imports and try again.";
        int total = 0;
        foreach (string path in Directory.EnumerateFileSystemEntries(plan.Folder, "*", options).Order(StringComparer.OrdinalIgnoreCase))
        {
            cancellation.ThrowIfCancellationRequested();
            string name = Path.GetFileName(path);
            bool isFolder = Directory.Exists(path);
            if (!isFolder && !IsPak(name))
            {
                if (IsData(name))
                {
                    Add(loose, name, null, name);
                }
                continue;
            }
            var mod = new ImportMod(name, isFolder && IsBiomeFolder(name));
            try
            {
                if (isFolder)
                {
                    foreach (string file in Directory.EnumerateFiles(path, "*", nested))
                    {
                        cancellation.ThrowIfCancellationRequested();
                        string relative = Path.GetRelativePath(plan.Folder, file).Replace(Path.DirectorySeparatorChar, '/');
                        if (IsPak(file))
                        {
                            ReadPak(mod, relative, relative[(name.Length + 1)..] + "/");
                        }
                        else if (IsData(file))
                        {
                            Add(mod, relative, null, mod.Direct ? relative : relative[(name.Length + 1)..]);
                        }
                    }
                }
                else
                {
                    ReadPak(mod, name, "");
                }
            }
            catch (Exception e) when (e is InvalidDataException or IOException or UnauthorizedAccessException)
            {
                // a damaged archive must never leave a partially selectable mod.
                mod = new ImportMod(name, false) { Problem = $"Couldn't read {name}. {e.Message}" };
            }
            if (total > maxEntries)
            {
                throw new InvalidDataException(tooMany);
            }
            if (mod.Folders.Count == 0)
            {
                mod.Problem ??= $"No MBIN, MXML or EXML files found in {name}.";
            }
            plan._mods.Add(mod);
        }
        if (loose.Folders.Count != 0)
        {
            while (plan._mods.Any(mod => mod.Name == loose.Name))
            {
                loose.Name += " (files)";
            }
            plan._mods.Add(loose);
        }
        return plan;

        void ReadPak(ImportMod mod, string archive, string prefix)
        {
            using var pak = IImportPak.Open(SafePaths.Inside(plan.Folder, archive), cancellation);
            foreach (string entry in pak.FileNames)
            {
                cancellation.ThrowIfCancellationRequested();
                if (IsData(entry))
                {
                    Add(mod, archive, entry, prefix + entry.Replace('\\', '/'));
                }
            }
        }

        void Add(ImportMod mod, string file, string? entry, string display)
        {
            if (++total > maxEntries)
            {
                throw new InvalidDataException(tooMany);
            }
            mod.Add(file, entry, display);
        }

        static bool IsData(string path) => Path.GetExtension(path).ToLowerInvariant() is ".mbin" or ".mxml" or ".exml";
        static bool IsPak(string path) => Path.GetExtension(path).Equals(".pak", StringComparison.OrdinalIgnoreCase);
    }
}
