namespace Plumgen.GameFiles.Tests;

/// <summary>
/// shared data for the standalone c# tests.
/// </summary>
public static class RepoFiles
{
    /// <summary>locate the solution from either test assembly.</summary>
    public static string Root { get; } = FindRoot();

    public static string Content => PathOf("Content");

    // optional byte-for-byte comparisons use an independently extracted game snapshot.
    public static bool HasGameFiles => !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("PLUMGEN_TEST_DATA"));

    public static string SnapshotRoot => HasGameFiles ? Path.GetFullPath(Environment.GetEnvironmentVariable("PLUMGEN_TEST_DATA")!)
        : PathOf("tests", "Fixtures");

    public static string Vanilla => HasGameFiles ? new AppFolders(SnapshotRoot).VanillaMxmls : PathOf("tests", "Fixtures", "Vanilla");

    public static void RequireGameFiles() =>
        Assert.SkipUnless(HasGameFiles, "Set PLUMGEN_TEST_DATA to the reference workspace.");

    public static string PathOf(params string[] parts) => Path.Combine([Root, .. parts]);

    private static string FindRoot()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "Plumgen.slnx")))
        {
            folder = folder.Parent;
        }
        return folder?.FullName ?? throw new InvalidOperationException("The tests must run inside the PLUMGEN repo.");
    }
}
