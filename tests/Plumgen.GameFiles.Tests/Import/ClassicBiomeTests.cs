using System.Text;
using Plumgen.GameFiles.Import;
using Plumgen.GameFiles.MbinCompiler;

namespace Plumgen.GameFiles.Tests.Import;

public class ClassicBiomeTests
{
    private static byte[] Header(string type, string tag, int size)
    {
        byte[] file = new byte[96 + size];
        Convert.FromHexString("CCCCCCCCC4090000").CopyTo(file, 0);
        Encoding.ASCII.GetBytes(tag).CopyTo(file, 8);
        Encoding.ASCII.GetBytes("c" + type).CopyTo(file, 24);
        return file;
    }

    [Theory]
    [InlineData("MBINCompiler1.0", 0x378, 0x2C4, 0x348)]
    [InlineData("MBINCver1.13.2", 0x388, 0x2D8, 0x358)]
    [InlineData("MBINCver1.24.3", 0x398, 0x2D8, 0x358)]
    [InlineData("MBINCver1.38.3", 0x3B0, 0x2D8, 0x36C)]
    public async Task Stamped_pre_next_objects_import_without_a_download(string tag, int stride, int placement, int scale)
    {
        using var folder = new TemporaryFolder();
        Directory.CreateDirectory(folder.File("BIOMES"));
        byte[] file = Header("GcExternalObjectList", tag, 80 + stride * 2);
        file[96 + 16] = 64;
        file[96 + 24] = 2;
        foreach (int i in new[] { 16, 32, 48 })
        {
            file[96 + i + 12] = 1;
        }
        for (int i = 0; i < 2; i++)
        {
            int at = 96 + 80 + i * stride;
            "MODELS/TREE.SCENE.MBIN"u8.CopyTo(file.AsSpan(at + 8));
            "FOREST"u8.CopyTo(file.AsSpan(at + placement));
            BitConverter.GetBytes(6.5f + i).CopyTo(file, at + scale + 4);
        }
        File.WriteAllBytes(folder.File("BIOMES/TREE.MBIN"), file);
        var ct = TestContext.Current.CancellationToken;
        using var staged = await BiomeImportSource.PrepareAsync(folder.Path, "", new MbinCompilerUpdates(new HttpClient()),
            _ => throw new InvalidOperationException(), cancellation: ct);
        var result = BiomeFolderImport.Import(staged.Folder, ImportGameVersion.BeforeNext, cancellation: ct);
        var trees = Assert.Single(result.Biomes).Landmarks;
        Assert.Equal(2, trees.Count);
        Assert.Equal("FOREST", trees[0].Placement);
        Assert.Equal(7.5, trees[1].MaxScale);
    }

    [Theory]
    [InlineData(-1L, 1)]
    [InlineData(8L, 1)]
    [InlineData(long.MaxValue, 1)]
    [InlineData(64L, int.MaxValue)]
    [InlineData(64L, -1)]
    [InlineData(64L, 2)]
    public void Classic_lists_cannot_read_outside_the_body(long pointer, int count)
    {
        byte[] file = Header("GcExternalObjectList", "MBINCompiler1.0", 80 + 0x378);
        BitConverter.GetBytes(pointer).CopyTo(file, 112);
        BitConverter.GetBytes(count).CopyTo(file, 120);
        file[124] = file[140] = file[156] = 1;
        Assert.Throws<InvalidDataException>(() => ClassicBiomes.Read(MbinSignature.Read(file), file));
    }

    [Fact]
    public void Named_templates_need_a_matching_format_and_guid()
    {
        byte[] file = Header("GcBiomeFileList", "", 0);
        Convert.FromHexString("0200042F0000042F000166115A3FE64A1D51").CopyTo(file, 6);
        var header = MbinSignature.Read(file);
        Assert.Equal("v4.47.0-pre1", header.Stamp);
        Assert.Equal(header.Stamp, LegacyLibrary.Match(header)?.Version);
        Assert.Null(LegacyLibrary.Match(header with { Guid = 7 }));
        Assert.Null(LegacyLibrary.Match(header with { Format = 3300 }));
        Assert.Throws<InvalidDataException>(() => MbinSignature.Read(file[..95]));
        file[24] = (byte)'x';
        Assert.Null(LegacyLibrary.Match(MbinSignature.Read(file)));
    }
}
