using System.Text.RegularExpressions;

namespace Plumgen.GameFiles;

/// <summary>
/// records operations and failures after <see cref="Start"/> initializes the log. logging failures must never
/// interrupt the operation being reported.
/// </summary>
public static class Log
{
    /// <summary>at startup, a log bigger than this is renamed to <c>plumgen.old.log</c> and a new one is started.</summary>
    public const long MaxSizeInBytes = 5 * 1024 * 1024;

    private static readonly Lock WriteLock = new(); // one writer at a time (background tasks log too)

    // redact account paths before writing diagnostics that may be shared.
    private static readonly Regex? UserProfile = PathPattern(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
    private static readonly Regex? UserName = Environment.UserName.Length > 0
        ? new Regex(@"(?<=[\\/])" + Regex.Escape(Environment.UserName) + @"(?=[\\/])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)
        : null;
    private static readonly Regex WebQuery = new(@"(https?://[^\s?#]+)[?#]\S+", RegexOptions.NonBacktracking | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex Email = new(@"[\w.+%-]+@[\w.-]+\.\w+", RegexOptions.NonBacktracking);
    private static string? _filePath;

    /// <summary>starts writing to <paramref name="filePath"/> (appending to what's already there).</summary>
    public static void Start(string filePath)
    {
        lock (WriteLock)
        {
            _filePath = filePath;
            try
            {
                var file = new FileInfo(filePath);
                if (file.Exists && file.Length > MaxSizeInBytes)
                {
                    file.MoveTo(OldLogPath(filePath), overwrite: true);
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // keep the existing log if rotation fails.
            }
        }
    }

    /// <summary>masks account paths, email addresses and url parameters before writing diagnostics.</summary>
    public static string Private(string text)
    {
        text = WebQuery.Replace(text, "$1");
        text = Email.Replace(text, "<EMAIL>");
        if (UserProfile is not null)
        {
            text = UserProfile.Replace(text, "%USERPROFILE%");
        }
        return UserName is null ? text : UserName.Replace(text, "<USER>");
    }

    // match complete path segments with either separator. a short username can be a prefix of another.
    private static Regex? PathPattern(string folder)
    {
        folder = Path.TrimEndingDirectorySeparator(folder);
        if (folder.Length < 2)
        {
            return null;
        }
        // match only at a path boundary to avoid replacing a directory inside a longer path.
        string pattern = @"(?<![\w.\-])" + string.Join(@"[\\/]", folder.Split('\\', '/').Select(Regex.Escape)) + @"(?![\w.\-])";
        return new Regex(pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    }

    /// <summary>archive path used during log rotation.</summary>
    public static string OldLogPath(string filePath) =>
        Path.Combine(Path.GetDirectoryName(filePath) ?? "", Path.GetFileNameWithoutExtension(filePath) + ".old.log");

    public static void Info(string message) => Write("INFO", message, null);

    public static void Warning(string message, Exception? exception = null) => Write("WARNING", message, exception);

    public static void Error(string message, Exception? exception = null) => Write("ERROR", message, exception);

    private static void Write(string level, string message, Exception? exception)
    {
        // e.g. "2026-10-27 14:03:51.207 [error] importing biomes folder: ..." + the exception's details below it
        string entry = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} [{level}] {message}{Environment.NewLine}";
        if (exception is not null)
        {
            entry += exception + Environment.NewLine;
        }
        entry = Private(entry);

        lock (WriteLock)
        {
            if (_filePath is null)
            {
                return;
            }
            try
            {
                File.AppendAllText(_filePath, entry);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // a logging failure must not mask the original error.
            }
        }
    }
}
