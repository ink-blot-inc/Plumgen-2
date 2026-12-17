using Plumgen.GameFiles;
using Plumgen.GameFiles.MbinCompiler;
using Plumgen.GameFiles.Settings;

namespace Plumgen.App.Export;

/// <summary>
/// chooses the verified libmbin library and handles optional github updates.
/// </summary>
public sealed class ExportServices
{
    // share one client across update requests. limit buffered responses to 16 mib.
    private static readonly HttpClient Web = new(new GitHubHandler()) { Timeout = TimeSpan.FromSeconds(20), MaxResponseContentBufferSize = 16 * 1024 * 1024 };

    public Func<string, string?, IMbinCompiler?>? MbinCompiler { get; init; }

    public IMbinCompiler? InstalledCompiler(AppFolders folders, UserSettings settings)
    {
        string version = settings.MbinCompilerVersion;
        if (MbinCompiler is null)
        {
            return LibMbin.Installed(version, folders.LogFile);
        }
        if (!MbinCompilerUpdates.IsValidVersion(version))
        {
            return null;
        }
        string path = folders.CompilerLibrary(version);
        return File.Exists(path) ? MbinCompiler(path, settings.MbinCompilerSha256) : null;
    }

    public string CurrentVersion(AppFolders folders, UserSettings settings) =>
        InstalledCompiler(folders, settings) is LibMbin library ? library.Version : settings.MbinCompilerVersion;

    public Task<string> InstallAsync(MbinCompilerRelease release, AppFolders folders) => MbinCompiler is null
        ? Updates.InstallAsync(release) : Updates.DownloadAsync(release, folders.CompilerLibrary(release.Version));

    /// <summary>checks github releases and downloads compiler updates.</summary>
    public required MbinCompilerUpdates Updates { get; init; }

    /// <summary>creates the production update service with the shared http client.</summary>
    public static ExportServices Real() => new()
    {
        Updates = new MbinCompilerUpdates(Web),
    };
}
