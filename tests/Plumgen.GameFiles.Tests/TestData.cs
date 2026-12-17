namespace Plumgen.GameFiles.Tests;

/// <summary>resolves fixture paths relative to the test binaries.</summary>
public static class TestData
{
    public static string PathOf(params string[] parts) => Path.Combine([AppContext.BaseDirectory, "TestData", .. parts]);
}
