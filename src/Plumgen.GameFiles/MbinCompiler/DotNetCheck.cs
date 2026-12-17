using System.Text;
using System.Text.RegularExpressions;

namespace Plumgen.GameFiles.MbinCompiler;

/// <summary>reports missing runtime dependencies for an external compiler based on .net host exit codes.</summary>
/// <param name="DotNetMissing">true: mbincompiler can't start because its .net runtime isn't installed.</param>
/// <param name="NeededVersion">the .net it needs, e.g. "8"; null if unknown.</param>
/// <param name="DownloadPage">where to get it.</param>
public sealed partial record DotNetCheck(bool DotNetMissing, string? NeededVersion, string DownloadPage)
{
    /// <summary>microsoft's page with every .net version.</summary>
    public const string AllVersionsPage = "https://dotnet.microsoft.com/download/dotnet";

    /// <summary>
    /// the .net runtime needed by mbincompiler v7.
    /// </summary>
    public const string MbinCompilerDotNet = "8";

    /// <summary>no missing runtime detected. includes cases where the compiler is unavailable for a check.</summary>
    public static DotNetCheck Fine { get; } = new(false, null, AllVersionsPage);

    /// <summary>e.g. ".net 8 runtime".</summary>
    public string RuntimeName => NeededVersion is null ? ".NET Runtime" : $".NET {NeededVersion} Runtime";

    // host exit codes for missing runtime components or an unavailable framework version. see dotnet/runtime
    // documentation on host error codes.
    private static readonly int[] RuntimeMissingCodes = [unchecked((int)0x80008081), unchecked((int)0x80008083), unchecked((int)0x80008096)];

    /// <summary>identifies .net host errors caused by a missing runtime.</summary>
    /// <remarks>on linux and macos an exit code is one byte, so there they arrive as their last byte (<c>0x96</c> = 150).</remarks>
    public static bool MeansRuntimeMissing(int exitCode) =>
        RuntimeMissingCodes.Contains(exitCode) || (!OperatingSystem.IsWindows() && RuntimeMissingCodes.Any(code => (code & 0xFF) == exitCode));

    /// <summary>
    /// interprets the compiler exit code. read the executable's runtime configuration if the diagnostic output omits
    /// the version.
    /// </summary>
    public static DotNetCheck FromExit(int exitCode, string errorOutput, string exe)
    {
        if (!MeansRuntimeMissing(exitCode))
        {
            return Fine;
        }
        string? version = FrameworkVersion().Match(errorOutput) is { Success: true } named ? named.Groups[1].Value : TargetVersion(exe);
        // accept only the known microsoft download address. a link without a version may point to a different major
        // release.
        string page = DownloadLink().Match(errorOutput) is { Success: true } link && link.Value.Contains("framework_version=", StringComparison.Ordinal) ? link.Value
            : version is not null ? $"{AllVersionsPage}/{version}.0" : AllVersionsPage;
        return new DotNetCheck(true, version, page);
    }

    /// <summary>checks the install directories for the runtime required by an external mbincompiler build.</summary>
    public static DotNetCheck FindInstalled(IEnumerable<string>? dotNetFolders = null)
    {
        if (!OperatingSystem.IsWindows() && dotNetFolders is null)
        {
            return Fine;
        }
        bool found = (dotNetFolders ?? DotNetFolders()).Any(folder =>
        {
            string runtimes = Path.Combine(folder, "shared", "Microsoft.NETCore.App");
            return Directory.Exists(runtimes) && Directory.EnumerateDirectories(runtimes, MbinCompilerDotNet + ".*").Any();
        });
        return found ? Fine : new DotNetCheck(true, MbinCompilerDotNet, $"{AllVersionsPage}/{MbinCompilerDotNet}.0");
    }

    // check the runtime override and the default installation directory.
    private static IEnumerable<string> DotNetFolders()
    {
        foreach (string variable in new[] { "DOTNET_ROOT", "DOTNET_ROOT(x64)" })
        {
            if (Environment.GetEnvironmentVariable(variable) is { Length: > 0 } root)
            {
                yield return root;
            }
        }
        yield return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "dotnet");
    }

    // the .net version a program is built for, from the settings inside it ("tfm": "net8.0" -> "8")
    private static string? TargetVersion(string exe)
    {
        try
        {
            string text = Encoding.Latin1.GetString(File.ReadAllBytes(exe));
            return TargetFramework().Match(text) is { Success: true } match ? match.Groups[1].Value : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    [GeneratedRegex(@"Framework: 'Microsoft\.NETCore\.App', version '(\d+)\.")]
    private static partial Regex FrameworkVersion();

    [GeneratedRegex(@"https://aka\.ms/dotnet-core-applaunch\?[A-Za-z0-9_.=&\-]+")]
    private static partial Regex DownloadLink();

    [GeneratedRegex("\"tfm\":\\s*\"net(\\d+)\\.\\d+\"")]
    private static partial Regex TargetFramework();
}
