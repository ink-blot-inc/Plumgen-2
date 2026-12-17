using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Plumgen.GameFiles.MbinCompiler;

/// <summary>download location, byte count and sha-256 digest for one release asset.</summary>
public sealed record ReleaseFile(string Name, long Size, string? Sha256, Uri Download);

/// <summary>an mbincompiler release, e.g. "v7.04.1".</summary>
public sealed record MbinCompilerRelease(string Version, IReadOnlyList<ReleaseFile> Files);

/// <summary>checks github releases for compatible compiler updates and downloads the selected version.</summary>
public sealed partial class MbinCompilerUpdates
{
    /// <summary>latest compiler release endpoint.</summary>
    public static readonly Uri LatestRelease = new("https://api.github.com/repos/monkeyman192/MBINCompiler/releases/latest");

    /// <summary>the upstream .net 10 library asset.</summary>
    public const string ProgramFile = "libMBIN-dotnet10.dll";
    public const int MaxSize = 4000 * 1024;

    /// <summary>
    /// validates <paramref name="version"/> before using it in a library filename. reject path separators and
    /// consecutive dots.
    /// </summary>
    public static bool IsValidVersion(string version) => VersionText().IsMatch(version) && !version.Contains("..", StringComparison.Ordinal);

    [GeneratedRegex("^[A-Za-z0-9][A-Za-z0-9._-]{0,63}\\z")]
    private static partial Regex VersionText();

    private readonly HttpClient _http;

    /// <param name="http">client used for release metadata and downloads.</param>
    public MbinCompilerUpdates(HttpClient http)
    {
        _http = http;
    }

    /// <summary>fetches the latest release metadata.</summary>
    /// <exception cref="HttpRequestException">the release request failed.</exception>
    /// <exception cref="InvalidDataException">the response lacks valid release data.</exception>
    public async Task<MbinCompilerRelease> LatestAsync(CancellationToken cancellation = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, LatestRelease);
        request.Headers.UserAgent.Add(new ProductInfoHeaderValue("PLUMGEN", "2")); // the release api requires a user agent.
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        using HttpResponseMessage response = await _http.SendAsync(request, cancellation).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        string json = await response.Content.ReadAsStringAsync(cancellation).ConfigureAwait(false);
        try
        {
            using JsonDocument document = JsonDocument.Parse(json);
            JsonElement root = document.RootElement;
            var files = root.GetProperty("assets").EnumerateArray().Select(asset => new ReleaseFile(
                asset.GetProperty("name").GetString()!,
                asset.GetProperty("size").GetInt64(),
                asset.TryGetProperty("digest", out JsonElement digest) && digest.GetString() is { } d && d.StartsWith("sha256:", StringComparison.Ordinal)
                    ? d["sha256:".Length..].ToLowerInvariant()
                    : null,
                new Uri(asset.GetProperty("browser_download_url").GetString()!))).ToList();
            string version = root.GetProperty("tag_name").GetString()!;
            if (!IsValidVersion(version))
            {
                throw new InvalidDataException($"GitHub's answer about MBINCompiler has an unexpected version name: '{version}'.");
            }
            return new MbinCompilerRelease(version, files);
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException or FormatException or ArgumentNullException)
        {
            throw new InvalidDataException($"GitHub's answer about MBINCompiler wasn't as expected: {e.Message}", e);
        }
    }

    public async Task<string> InstallAsync(MbinCompilerRelease release, CancellationToken cancellation = default)
    {
        if (release.Version == LibMbin.Bundled)
        {
            if (release.Files.FirstOrDefault(f => f.Name == ProgramFile)?.Sha256 != LibMbin.BundledDigest)
            {
                throw new InvalidDataException("This release no longer matches the included library.");
            }
            return await DownloadAsync(release, LibMbin.CachePath(release.Version), cancellation).ConfigureAwait(false);
        }
        if (!LibMbin.IsNewer(release.Version, LibMbin.Bundled))
        {
            throw new InvalidDataException("This version cannot replace the bundled compiler.");
        }
        string target = LibMbin.CachePath(release.Version);
        string hash = await DownloadAsync(release, target, cancellation).ConfigureAwait(false);
        string receipt = target + ".sha256";
        string temporary = receipt + "." + Guid.NewGuid().ToString("N");
        try
        {
            await LibMbin.WriteNewAsync(temporary, System.Text.Encoding.ASCII.GetBytes(hash), cancellation).ConfigureAwait(false);
            File.Move(temporary, receipt, overwrite: true);
            using var probe = await LibMbin.Session.StartAsync(release.Version, cancellation).ConfigureAwait(false);
            byte[] example = "<Data template=\"cGcExternalObjectList\" />"u8.ToArray();
            byte[]? binary = await probe.ConvertAsync(example, false, cancellation).ConfigureAwait(false);
            if (binary is null || MbinSignature.Read(binary).Stamp != release.Version ||
                await probe.ConvertAsync(binary, true, cancellation).ConfigureAwait(false) is null)
            {
                throw new InvalidDataException("The library failed its conversion check.");
            }
            return hash;
        }
        catch
        {
            File.Delete(receipt);
            throw;
        }
        finally
        {
            File.Delete(temporary);
        }
    }

    internal Task<string> InstallLegacyAsync(LegacyLibrary library, CancellationToken cancellation)
    {
        const string name = "libMBIN.dll";
        var file = new ReleaseFile(name, library.Size, library.Hash,
            new Uri($"https://github.com/monkeyman192/MBINCompiler/releases/download/{library.Version}/{name}"));
        return DownloadFileAsync(library.Version, file, name, LibMbin.CachePath(library.Version), cancellation);
    }

    public Task<string> DownloadAsync(MbinCompilerRelease release, string target, CancellationToken cancellation = default)
    {
        ReleaseFile file = release.Files.FirstOrDefault(f => f.Name == ProgramFile)
            ?? throw new InvalidDataException($"MBINCompiler {release.Version} has no {ProgramFile}.");
        return DownloadFileAsync(release.Version, file, ProgramFile, target, cancellation);
    }

    private async Task<string> DownloadFileAsync(string version, ReleaseFile file, string name, string target, CancellationToken cancellation)
    {
        string expected = $"https://github.com/monkeyman192/MBINCompiler/releases/download/{version}/{name}";
        if (!IsValidVersion(version) || file.Download.AbsoluteUri != expected || file.Sha256 is not { Length: 64 })
        {
            throw new InvalidDataException("The release is missing its official download URL or SHA-256 checksum.");
        }
        if (file.Size <= 0 || file.Size > MaxSize)
        {
            throw new InvalidDataException(
                $"MBINCompiler {version} has an unexpected download size. Check the official release before trying again.");
        }
        using var request = new HttpRequestMessage(HttpMethod.Get, file.Download);
        request.Headers.UserAgent.Add(new ProductInfoHeaderValue("PLUMGEN", "2"));
        using HttpResponseMessage response = await _http.SendAsync(request, cancellation).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        byte[] content = await response.Content.ReadAsByteArrayAsync(cancellation).ConfigureAwait(false);

        bool badSize = content.Length != file.Size;
        bool badHash = Convert.ToHexStringLower(SHA256.HashData(content)) != file.Sha256;
        if (badSize || badHash)
        {
            Log.Error($"MBINCompiler download failed its check (size {content.Length}, expected {file.Size}, sha256 {file.Sha256})");
            throw new InvalidDataException("The downloaded MBINCompiler doesn't match what GitHub says it should be, so PLUMGEN didn't save it. Try again later.");
        }

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(target))!);
        string temporary = target + "." + Guid.NewGuid().ToString("N") + ".download";
        try
        {
            await LibMbin.WriteNewAsync(temporary, content, cancellation).ConfigureAwait(false);
            File.Move(temporary, target, overwrite: true);
        }
        finally
        {
            File.Delete(temporary);
        }
        Log.Info($"Downloaded MBINCompiler {version} to {target}");
        return file.Sha256;
    }
}
