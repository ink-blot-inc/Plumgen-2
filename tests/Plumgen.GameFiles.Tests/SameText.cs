namespace Plumgen.GameFiles.Tests;

/// <summary>compares two files' text, ignoring line-break style.</summary>
/// <remarks>
/// plumgen writes "\n" line breaks. on windows, git may check the repo's files out with "\r\n" instead
/// (.gitattributes: text=auto), so a byte-for-byte comparison would fail there although the files are the same.
/// </remarks>
public static class SameText
{
    public static void AssertFilesEqual(string expectedPath, string actualPath) =>
        Assert.Equal(Normalized(File.ReadAllText(expectedPath)), Normalized(File.ReadAllText(actualPath)));

    private static string Normalized(string text) => text.Replace("\r\n", "\n");
}
