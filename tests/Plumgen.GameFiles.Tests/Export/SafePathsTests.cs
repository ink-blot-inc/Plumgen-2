using Plumgen.GameFiles.Export;

namespace Plumgen.GameFiles.Tests.Export;

public class SafePathsTests
{
    [Theory]
    [InlineData("../name")]
    [InlineData(@"one\..\two")]
    [InlineData(@"C:\name")]
    [InlineData(@"\\server\share")]
    [InlineData("item:stream")]
    [InlineData("dir/NUL.txt")]
    [InlineData("dir./file")]
    [InlineData("name\n")]
    public void Rejects_unsafe_names_on_every_platform(string name)
    {
        using var folder = new TemporaryFolder();
        Assert.Throws<InvalidDataException>(() => SafePaths.Inside(folder.Path, name));
    }

    [Fact]
    public void Nested_paths_stay_inside_the_folder()
    {
        using var folder = new TemporaryFolder();
        Assert.Equal(Path.Combine(folder.Path, "a", "b", "c"), SafePaths.Inside(folder.Path, @"a/b\c"));
        if (!OperatingSystem.IsWindows())
        {
            using var elsewhere = new TemporaryFolder();
            Directory.CreateSymbolicLink(folder.File("a"), elsewhere.Path);
            Assert.Throws<InvalidDataException>(() => SafePaths.Inside(folder.Path, "a/b/c"));
        }
    }
}
