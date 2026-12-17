using Plumgen.GameFiles.Import;
using Plumgen.GameFiles.MbinCompiler;

namespace Plumgen.GameFiles.Tests.MbinCompiler;

public class LibMbinTests
{
    [Theory]
    [InlineData("v7.15.2-pre1", false)]
    [InlineData("v7.15.2-pre2", true)]
    [InlineData("v7.15.2", true)]
    [InlineData("v7.16.0-pre1", true)]
    [InlineData("v7.07.1", false)]
    [InlineData("../bad", false)]
    [InlineData("v7.16.0-invalid", false)]
    public void Only_newer_releases_are_offered(string candidate, bool expected) =>
        Assert.Equal(expected, LibMbin.IsNewer(candidate, "v7.15.2-pre1"));

    [Fact]
    public void Only_the_original_bytes_pass_verification()
    {
        using var folder = new TemporaryFolder();
        string copy = folder.File("libMBIN.dll");
        byte[] library = LibMbin.ReadVerified(LibMbin.Bundled);
        File.WriteAllBytes(copy, library);
        Assert.Equal(library, LibMbin.VerifyFile(copy, LibMbin.BundledDigest));
        library[^1] ^= 1;
        File.WriteAllBytes(copy, library);
        Assert.Throws<InvalidDataException>(() => LibMbin.VerifyFile(copy, LibMbin.BundledDigest));
        Assert.Throws<InvalidDataException>(() => LibMbin.VerifyFile(copy, ""));
        File.WriteAllBytes(copy, new byte[MbinCompilerUpdates.MaxSize + 1]);
        Assert.Throws<InvalidDataException>(() => LibMbin.VerifyFile(copy, LibMbin.BundledDigest));
    }

    [Fact]
    public void A_stamp_alone_never_picks_a_library()
    {
        var header = MbinSignature.Read(Convert.FromHexString("CCCCCCCCCCCCCCCCE40C04006F24E5A5515B38FDE032EFD9062D000100000000"));
        Assert.Equal("v6.45.0-pre1", header.Stamp);
        Assert.Equal(header.Stamp, LegacyLibrary.Match(header)?.Version);
        Assert.Equal(header.Stamp, LegacyLibrary.Match(header with { Stamp = null })?.Version);
        Assert.Null(LegacyLibrary.Match(header with { NameHash = 0x79FEF5EB }));
        Assert.Null(LegacyLibrary.Match(header with { Guid = 123 }));
    }

    [Theory]
    [InlineData("54D4FE6C35227595", "v5.04.0-pre1")]
    [InlineData("84EA7D7B5D2E85A0", "v5.12.0-pre1")]
    [InlineData("FE82D4CE61E16B6C", "v5.29.0-pre1")]
    public void Worlds_part_one_objects_select_the_verified_exml_reader_by_layout(string guid, string version)
    {
        var header = MbinSignature.Read(Convert.FromHexString("CCCCCCCCCCCCCCCCE40C04006F24E5A5" + guid + "0000000000000000"));
        var reader = Assert.IsType<LegacyLibrary>(LegacyLibrary.Match(header));
        Assert.Equal(version, reader.Version);
        Assert.True(reader.UsesExml);
        Assert.Null(LegacyLibrary.Match(header with { NameHash = 0xD7B3E587 }));
    }

    [Fact]
    public async Task An_existing_editable_copy_takes_precedence_over_its_binary()
    {
        using var folder = new TemporaryFolder();
        Directory.CreateDirectory(folder.File("BIOMES"));
        File.WriteAllText(folder.File("BIOMES/Tree.MXML"), "<Data/>");
        File.WriteAllText(folder.File("BIOMES/Tree.MBIN"), "unreadable");
        using var source = await BiomeImportSource.PrepareAsync(folder.Path, "", new MbinCompilerUpdates(new HttpClient()),
            _ => throw new InvalidOperationException(), cancellation: TestContext.Current.CancellationToken);
        Assert.NotEqual(folder.Path, source.Folder);
        Assert.Equal("<Data/>", File.ReadAllText(Path.Combine(source.Folder, "BIOMES", "Tree.MXML")));
        Assert.Equal("unreadable", File.ReadAllText(folder.File("BIOMES/Tree.MBIN")));
    }
}
