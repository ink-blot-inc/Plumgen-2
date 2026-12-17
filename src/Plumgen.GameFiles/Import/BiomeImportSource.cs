using Plumgen.GameFiles.Export;
using Plumgen.GameFiles.MbinCompiler;
using Plumgen.GameFiles.Paks;

namespace Plumgen.GameFiles.Import;

/// <summary>stage the selected files privately. the existing xml reader still handles merging,
/// ordering, version-specific interpretation, templates and bulk updates.</summary>
public sealed class BiomeImportSource : IDisposable
{
    private readonly DirectoryInfo _temporary = Directory.CreateTempSubdirectory("PLUMGEN-");
    private readonly record struct Pending(ImportEntry File, string Target, bool Binary);
    private readonly Dictionary<string, HashSet<string>> _roots = new(StringComparer.Ordinal);

    public string Folder => Path.Combine(_temporary.FullName, "Imports");

    private BiomeImportSource() { }

    public ImportResult ImportMod(string name, ImportGameVersion version) =>
        BiomeFolderImport.Import(Folder, version, modFolders: _roots[name]);

    // the non-interactive entry point only uses recognized roots and loose files.
    public static async Task<BiomeImportSource> PrepareAsync(string folder, string selectedVersion, MbinCompilerUpdates updates,
        Func<string, Task<bool>> approve, IProgress<WorkProgress>? progress = null, CancellationToken cancellation = default)
    {
        ImportPlan plan = await Task.Run(() => ImportPlan.Scan(folder, cancellation), cancellation);
        foreach (var mod in plan.Mods)
        {
            if (mod.Problem is not null)
            {
                throw new InvalidDataException(mod.Problem);
            }
            if (mod.IsLoose)
            {
                foreach (var directory in mod.Folders)
                {
                    directory.Selected = true;
                }
            }
        }
        return await PrepareAsync(plan, selectedVersion, updates, approve, progress, cancellation);
    }

    public static async Task<BiomeImportSource> PrepareAsync(ImportPlan plan, string selectedVersion, MbinCompilerUpdates updates,
        Func<string, Task<bool>> approve, IProgress<WorkProgress>? progress = null, CancellationToken cancellation = default)
    {
        var source = new BiomeImportSource();
        try
        {
            var files = await Task.Run(() => source.PlanFiles(plan, cancellation), cancellation);
            await source.StageAsync(plan.Folder, files, selectedVersion, updates, approve, progress, cancellation);
            return source;
        }
        catch
        {
            source.Dispose();
            throw;
        }
    }

    private List<Pending> PlanFiles(ImportPlan plan, CancellationToken cancellation)
    {
        int total = plan.SelectedCount;
        if (total is 0 or > ImportPlan.MaxSelectedFiles)
        {
            throw new InvalidDataException($"Choose between 1 and {ImportPlan.MaxSelectedFiles:N0} files for this import.");
        }
        SafePaths.RejectLink(plan.Folder);
        var pending = new List<Pending>(total);
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var editable = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int index = 1;
        var used = plan.Mods.Where(m => m.Direct).Select(m => m.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (ImportMod mod in plan.Mods.Where(m => m.SelectedCount > 0))
        {
            // separate physical roots prevent collisions. the importer merges biomes2 etc.
            // logically, while bulk updates keep all roots from the same mod together.
            var roots = new HashSet<string>(StringComparer.Ordinal);
            _roots.Add(mod.Name, roots);
            foreach (var group in mod.Folders.Where(d => d.Selected).GroupBy(d => d.Root ?? d.Archive, StringComparer.OrdinalIgnoreCase))
            {
                string root = mod.Direct && group.Key == mod.Name ? mod.Name.ToUpperInvariant() : NextRoot();
                roots.Add(root);
                foreach (var file in group.SelectMany(d => d.Files))
                {
                    cancellation.ThrowIfCancellationRequested();
                    string target = Reserve(root + "/" + file.Relative, names);
                    bool binary = Path.GetExtension(target).Equals(".mbin", StringComparison.OrdinalIgnoreCase);
                    if (!binary)
                    {
                        editable.Add(Path.ChangeExtension(target, null));
                    }
                    pending.Add(new(file, target, binary));
                }
            }
        }
        // resolve editable twins before opening archives so their order cannot matter.
        pending.RemoveAll(item => item.Binary && editable.Contains(Path.ChangeExtension(item.Target, null)));
        return pending;

        string NextRoot()
        {
            string name;
            do
            {
                name = index == 1 ? "BIOMES" : $"BIOMES{index}";
                index++;
            }
            while (!used.Add(name));
            return name;
        }
    }

    private string Reserve(string relative, HashSet<string> names)
    {
        if (relative.Length > 1024 || relative.Count(c => c == '/') > 32)
        {
            throw new InvalidDataException("This import is too large. Split it into smaller folders.");
        }
        string path = SafePaths.Inside(Folder, relative);
        if (!names.Add(path))
        {
            throw new InvalidDataException($"Two files share the name {Path.GetFileNameWithoutExtension(path)}. Keep one copy in each folder.");
        }
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        return path;
    }

    private async Task StageAsync(string folder, List<Pending> files, string selectedVersion, MbinCompilerUpdates updates,
        Func<string, Task<bool>> approve, IProgress<WorkProgress>? progress, CancellationToken cancellation)
    {
        var budget = new ImportBudget(() => new DriveInfo(_temporary.FullName).AvailableFreeSpace);
        var sessions = new Dictionary<string, LibMbin.Session>(StringComparer.Ordinal);
        string? current = null;
        bool? bundledAvailable = null;
        async Task<byte[]?> TryAsync(string version, byte[] bytes)
        {
            if (!sessions.TryGetValue(version, out var session))
            {
                // bound the number of child processes even for a mod mixing many eras.
                if (sessions.Count >= 4)
                {
                    string oldest = sessions.Keys.First(key => key != current && key != LibMbin.Bundled);
                    sessions[oldest].Dispose();
                    sessions.Remove(oldest);
                }
                session = await LibMbin.Session.StartAsync(version, cancellation);
                sessions.Add(version, session);
            }
            return await session.ConvertAsync(bytes, true, cancellation);
        }
        int done = 0;
        string? active = null;
        try
        {
            // keep the archive open for one pass. a selected binary goes straight to
            // the worker without creating a second extracted copy on disk.
            foreach (var archive in files.GroupBy(p => p.File.ArchiveEntry is null ? null : p.File.File, StringComparer.Ordinal))
            {
                cancellation.ThrowIfCancellationRequested();
                active = archive.Key is null ? null : Path.GetFileName(archive.Key);
                using var pak = archive.Key is null ? null : IImportPak.Open(SafePaths.Inside(folder, archive.Key), cancellation);
                foreach (var item in archive)
                {
                    cancellation.ThrowIfCancellationRequested();
                    active = Path.GetFileName(item.Target);
                    string action = item.Binary ? "Decompiling" : "Preparing";
                    progress?.Report(new(++done, files.Count, $"{action} {active}"));
                    byte[] bytes;
                    if (pak is not null && item.File.ArchiveEntry is { } entry)
                    {
                        ReserveInput(item.Binary, pak.SizeOf(entry));
                        bytes = pak.ReadFile(entry);
                    }
                    else
                    {
                        using var input = File.OpenRead(SafePaths.Inside(folder, item.File.File));
                        long length = input.Length;
                        ReserveInput(item.Binary, length);
                        bytes = new byte[length];
                        await input.ReadExactlyAsync(bytes, cancellation);
                    }
                    if (item.Binary)
                    {
                        await ConvertAsync(item.Target, bytes);
                    }
                    else
                    {
                        await LibMbin.WriteNewAsync(item.Target, bytes, cancellation);
                    }
                }
            }
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            throw new InvalidDataException(active is null ? e.Message : $"{active}: {e.Message}", e);
        }
        finally
        {
            foreach (var session in sessions.Values)
            {
                session.Dispose();
            }
        }

        void ReserveInput(bool binary, long size)
        {
            if (binary)
            {
                budget.Binary(size);
            }
            else
            {
                budget.Xml(size);
            }
        }

        async Task ConvertAsync(string file, byte[] bytes)
        {
            MbinSignature header = MbinSignature.Read(bytes);
            // only deserialize the three templates the biome importer consumes.
            if (header.Template is null)
            {
                return;
            }
            string extension = header.NamedHeader ? ".EXML" : ".MXML";
            byte[]? xml;
            if (header.NamedHeader)
            {
                xml = ClassicBiomes.Read(header, bytes);
            }
            else
            {
                current ??= LibMbin.Installed(selectedVersion, "")?.Version ??
                    throw new InvalidDataException("Extract a fresh copy of PLUMGEN to restore libMBIN.");
                xml = await TryAsync(current, bytes);
            }
            if (!header.NamedHeader && xml is null && current != LibMbin.Bundled &&
                (bundledAvailable ??= LibMbin.Available(LibMbin.Bundled)))
            {
                xml = await TryAsync(LibMbin.Bundled, bytes);
            }
            if (xml is null && LegacyLibrary.Match(header) is { } older)
            {
                if (!sessions.ContainsKey(older.Version) && !LibMbin.Available(older.Version))
                {
                    progress?.Report(new(done, files.Count, $"Waiting for permission to download libMBIN {older.Version}"));
                    if (!await approve(older.Version))
                    {
                        throw new OperationCanceledException("Compatibility download declined.");
                    }
                    progress?.Report(new(done, files.Count, $"Downloading libMBIN {older.Version}"));
                    await updates.InstallLegacyAsync(older, cancellation);
                    progress?.Report(new(done, files.Count, $"Decompiling {active}"));
                }
                xml = await TryAsync(older.Version, bytes);
                if (older.UsesExml)
                {
                    extension = ".EXML";
                }
            }
            if (xml is null)
            {
                string stamp = header.Stamp is null ? "" : $" ({header.Stamp})";
                throw new InvalidDataException($"No compatible libMBIN{stamp}. Try importing decompiled MXML or EXML.");
            }
            if (header.Template == "GcExternalObjectList")
            {
                budget.Objects(xml.Length, bytes.Length);
                xml = StagedObjects.Pack(xml);
                budget.Packed(xml.Length);
                extension = StagedObjects.Extension;
            }
            else
            {
                budget.Xml(xml.Length);
            }
            await LibMbin.WriteNewAsync(Path.ChangeExtension(file, extension), xml, cancellation);
        }
    }

    public void Dispose()
    {
        try
        {
            _temporary.Delete(recursive: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Log.Warning("Couldn't remove the temporary import folder.", e);
        }
    }
}
