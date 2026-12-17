namespace Plumgen.GameFiles.Tests;

/// <summary>
/// an empty folder for one test, deleted afterwards:
/// <c>using var folder = new TemporaryFolder();</c>
/// </summary>
public sealed class TemporaryFolder : IDisposable
{
    public TemporaryFolder()
    {
        Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "plumgen-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path);
    }

    public string Path { get; }

    /// <summary>the full path of a file or folder inside this folder.</summary>
    public string File(string name) => System.IO.Path.Combine(Path, name);

    /// <remarks>
    /// on windows, a folder can stay in use for a moment after a program that ran in it has finished (e.g. a test's
    /// stand-in mbincompiler): deleting is tried again a few times before giving up.
    /// </remarks>
    public void Dispose()
    {
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                Directory.Delete(Path, recursive: true);
                return;
            }
            catch (IOException) when (attempt < 10)
            {
                Thread.Sleep(100);
            }
        }
    }
}
