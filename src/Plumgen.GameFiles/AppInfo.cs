using System.Reflection;

namespace Plumgen.GameFiles;

/// <summary>version information for the running build.</summary>
public static class AppInfo
{
    /// <summary>application version from <c>Directory.Build.props</c>.</summary>
    public static string Version { get; } = ReadVersion();

    private static string ReadVersion()
    {
        string? version = typeof(AppInfo).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        // strip the commit suffix from the build version.
        return version?.Split('+')[0] ?? "unknown";
    }
}
