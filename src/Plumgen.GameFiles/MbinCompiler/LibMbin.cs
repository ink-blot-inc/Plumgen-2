using System.Diagnostics;
using System.Security.Cryptography;
using Plumgen.GameFiles.Export;

namespace Plumgen.GameFiles.MbinCompiler;

/// <summary>uses the same host and runtime as the editor. each batch has a fresh
/// process, so a broken serializer cannot corrupt the open project.</summary>
public sealed class LibMbin(string version, string logFile) : IMbinCompiler
{
    public const string Bundled = "v7.15.2-pre1";
    internal const string BundledDigest = "3f97ad733eb6fe506464784f2d4601d97a3e1afaeaa24e184b083b6a34f4e411";
    public string Version { get; } = version;
    public string LogFile { get; } = logFile;

    // never trust a dll or checksum supplied in a portable project, preset or mod.
    // updates live in a per-user cache independent of the selected data directory.
    internal static string CachePath(string version)
    {
        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (!Path.IsPathFullyQualified(local) || !MbinCompilerUpdates.IsValidVersion(version))
        {
            throw new InvalidDataException("The local compiler cache is unavailable.");
        }
        return SafePaths.Inside(local, $"PLUMGEN/Compiler/libMBIN_{version}.dll");
    }

    internal static byte[] ReadVerified(string version)
    {
        if (version == Bundled)
        {
            try
            {
                return VerifyFile(SafePaths.Inside(AppContext.BaseDirectory, "Compiler/libMBIN.dll"), BundledDigest);
            }
            catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException)
            {
                // "check now" can repair a missing copy without modifying the application directory.
                return VerifyFile(CachePath(Bundled), BundledDigest);
            }
        }
        string path = CachePath(version);
        string hash;
        if (LegacyLibrary.ByVersion(version) is { } legacy)
        {
            hash = legacy.Hash;
        }
        else
        {
            SafePaths.RejectLink(path + ".sha256");
            using var receipt = File.OpenRead(path + ".sha256");
            if (receipt.Length != 64 || !IsNewer(version, Bundled))
            {
                throw new InvalidDataException();
            }
            byte[] text = new byte[64];
            receipt.ReadExactly(text);
            hash = System.Text.Encoding.ASCII.GetString(text);
        }
        return VerifyFile(path, hash);
    }

    internal static byte[] VerifyFile(string path, string hash)
    {
        SafePaths.RejectLink(path);
        using var file = File.OpenRead(path);
        if (file.Length is <= 0 or > MbinCompilerUpdates.MaxSize)
        {
            throw new InvalidDataException("Invalid libMBIN file size.");
        }
        byte[] bytes = new byte[file.Length];
        file.ReadExactly(bytes);
        if (hash != Convert.ToHexStringLower(SHA256.HashData(bytes)))
        {
            throw new InvalidDataException("libMBIN failed verification.");
        }
        return bytes;
    }

    public static bool Available(string version)
    {
        try
        {
            _ = ReadVerified(version);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            return false;
        }
    }

    public static bool IsNewer(string candidate, string current)
    {
        static System.Version? Parse(string tag)
        {
            if (!MbinCompilerUpdates.IsValidVersion(tag) || !tag.StartsWith('v'))
            {
                return null;
            }
            string[] parts = tag[1..].Split("-pre", StringSplitOptions.None);
            if (parts.Length > 2 || !System.Version.TryParse(parts[0], out var core) || core.Build < 0 || core.Revision >= 0)
            {
                return null;
            }
            int revision = int.MaxValue; // a final release sorts after its previews.
            if (parts.Length == 2 && (!int.TryParse(parts[1], out revision) || revision <= 0))
            {
                return null;
            }
            return new System.Version(core.Major, core.Minor, core.Build, revision);
        }
        return Parse(candidate) is { } next && Parse(current) is { } previous && next > previous;
    }

    public static LibMbin? Installed(string selected, string logFile)
    {
        if (IsNewer(selected, Bundled) && Available(selected))
        {
            return new(selected, logFile);
        }
        return Available(Bundled) ? new(Bundled, logFile) : null;
    }

    public Task<DotNetCheck> CheckDotNetAsync(CancellationToken cancellation = default) => Task.FromResult(DotNetCheck.Fine);

    public async Task<int> ConvertAsync(IReadOnlyList<string> folders, IProgress<WorkProgress>? progress = null,
        CancellationToken cancellation = default)
    {
        using var session = await Session.StartAsync(Version, cancellation).ConfigureAwait(false);
        int failures = 0;
        var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = false, AttributesToSkip = FileAttributes.ReparsePoint };
        foreach (string folder in folders)
        {
            SafePaths.RejectLink(folder);
            string[] files = Directory.EnumerateFiles(folder, "*", options)
                .Where(path => Path.GetExtension(path).ToLowerInvariant() is ".mbin" or ".mxml").ToArray();
            for (int i = 0; i < files.Length; ++i)
            {
                string source = files[i];
                bool decompile = Path.GetExtension(source).Equals(".mbin", StringComparison.OrdinalIgnoreCase);
                string target = Path.ChangeExtension(source, decompile ? ".MXML" : ".MBIN");
                progress?.Report(new WorkProgress(i + 1, files.Length, $"Converting {Path.GetFileName(source)}"));
                try
                {
                    byte[] bytes = await ReadInputAsync(source, cancellation).ConfigureAwait(false);
                    byte[]? result = await session.ConvertAsync(bytes, decompile, cancellation).ConfigureAwait(false);
                    if (result is null)
                    {
                        throw new InvalidDataException("The file format doesn't match this version of libMBIN.");
                    }
                    await WriteNewAsync(target, result, cancellation).ConfigureAwait(false);
                }
                catch (InvalidDataException e)
                {
                    Log.Warning($"libMBIN {Version} couldn't convert {Path.GetFileName(source)}.", e);
                    failures++;
                }
            }
        }
        return failures == 0 ? 0 : 1;
    }

    internal static async Task<byte[]> ReadInputAsync(string source, CancellationToken cancellation)
    {
        SafePaths.RejectLink(source);
        using var input = File.OpenRead(source);
        if (input.Length is <= 0 or > LibMbinWorker.Limit)
        {
            throw new InvalidDataException("The file is empty or larger than 64 MiB.");
        }
        byte[] bytes = new byte[input.Length];
        await input.ReadExactlyAsync(bytes, cancellation).ConfigureAwait(false);
        return bytes;
    }

    internal static async Task WriteNewAsync(string target, byte[] bytes, CancellationToken cancellation)
    {
        using var file = new FileStream(target, FileMode.CreateNew, FileAccess.Write);
        await file.WriteAsync(bytes, cancellation).ConfigureAwait(false);
    }

    internal sealed class Session : IDisposable
    {
        private readonly Process _process;

        private Session(string version)
        {
            string host = Environment.ProcessPath ?? throw new IOException("Couldn't locate PLUMGEN.");
            // integration tests and other hosts have a different entry point.
            if (System.Reflection.Assembly.GetEntryAssembly()?.GetName().Name != "PLUMGEN")
            {
                host = SafePaths.Inside(AppContext.BaseDirectory, OperatingSystem.IsWindows() ? "PLUMGEN.exe" : "PLUMGEN");
            }
            var start = new ProcessStartInfo(host)
            {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true,
                WorkingDirectory = AppContext.BaseDirectory
            };
            if (Path.GetFileNameWithoutExtension(host).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
            {
                start.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, "PLUMGEN.dll"));
            }
            start.ArgumentList.Add("--libmbin");
            start.ArgumentList.Add(version);
            // concurrent gc under wine intermittently produced nul runs in large
            // mxml files. keep the worker single-purpose and the ui runtime untouched.
            start.Environment["DOTNET_gcConcurrent"] = "0";
            start.Environment["DOTNET_GCHeapHardLimit"] = "40000000"; // 1 gib, hexadecimal
            _process = Process.Start(start) ?? throw new IOException("Couldn't start the file converter.");
        }

        public static async Task<Session> StartAsync(string version, CancellationToken cancellation)
        {
            Session session;
            try
            {
                session = new Session(version);
            }
            catch (System.ComponentModel.Win32Exception e)
            {
                throw new IOException("Windows couldn't start the file converter.", e);
            }
            try
            {
                await session.ExchangeAsync(null, false, cancellation).ConfigureAwait(false);
                return session;
            }
            catch
            {
                session.Dispose();
                throw;
            }
        }

        public Task<byte[]?> ConvertAsync(byte[] data, bool decompile, CancellationToken cancellation) =>
            ExchangeAsync(data, decompile, cancellation);

        private async Task<byte[]?> ExchangeAsync(byte[]? data, bool decompile, CancellationToken cancellation)
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
            timeout.CancelAfter(TimeSpan.FromSeconds(60));
            using var stop = timeout.Token.Register(Stop);
            try
            {
                if (data is not null)
                {
                    Stream pipe = _process.StandardInput.BaseStream;
                    await pipe.WriteAsync(BitConverter.GetBytes(decompile ? -data.Length : data.Length), timeout.Token).ConfigureAwait(false);
                    await pipe.WriteAsync(data, timeout.Token).ConfigureAwait(false);
                    await pipe.FlushAsync(timeout.Token).ConfigureAwait(false);
                }
                Stream response = _process.StandardOutput.BaseStream;
                var prefix = new byte[4];
                await response.ReadExactlyAsync(prefix, timeout.Token).ConfigureAwait(false);
                int size = BitConverter.ToInt32(prefix);
                if (data is null)
                {
                    return size == 1 ? null : throw new InvalidDataException("Incompatible libMBIN version.");
                }
                if (size == LibMbinWorker.WrongSchema)
                {
                    return null;
                }
                if (size is <= 0 or > LibMbinWorker.Limit)
                {
                    throw new InvalidDataException("libMBIN couldn't read this file.");
                }
                byte[] result = new byte[size];
                await response.ReadExactlyAsync(result, timeout.Token).ConfigureAwait(false);
                if (decompile && result.AsSpan().Contains((byte)0))
                {
                    throw new InvalidDataException("The converted XML contains invalid characters. No file was saved.");
                }
                return result;
            }
            catch (Exception e) when (e is IOException or InvalidOperationException or OperationCanceledException)
            {
                cancellation.ThrowIfCancellationRequested();
                throw new IOException("The file converter stopped or timed out. Check the file and compiler version.", e);
            }
        }

        private void Stop()
        {
            try
            {
                if (!_process.HasExited)
                {
                    _process.Kill();
                }
            }
            catch (InvalidOperationException)
            {
                // the worker already exited.
            }
        }

        public void Dispose()
        {
            try
            {
                if (!_process.HasExited)
                {
                    _process.StandardInput.BaseStream.Write(new byte[4]);
                    _process.StandardInput.BaseStream.Flush();
                    _process.WaitForExit(500);
                }
            }
            catch (IOException)
            {
                // the other end of the pipe closed first.
            }
            finally
            {
                Stop();
                _process.Dispose();
            }
        }
    }
}
