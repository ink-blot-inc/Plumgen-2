using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using Plumgen.GameFiles.Import;
using Plumgen.GameFiles.MbinCompiler;
using Plumgen.GameFiles.Paks;

namespace Plumgen.GameFiles.Tests.Paks;

public class PsarcFileTests
{
    [Fact]
    public async Task Review_can_trim_an_oversized_selection_to_one_hundred_thousand()
    {
        using var folder = new TemporaryFolder();
        var entries = Enumerable.Range(1, 100_000).Select(i => ($"BIOMES/{i}.MBIN", Array.Empty<byte>()))
            .Append(("BIOMES/Other/extra.MBIN", Array.Empty<byte>())).ToArray();
        File.WriteAllBytes(folder.File("Many.pak"), MakePak(false, entries));
        var ct = TestContext.Current.CancellationToken;
        var plan = ImportPlan.Scan(folder.Path, ct);
        Assert.Equal(100_001, plan.SelectedCount);
        Assert.Equal(100_000, ImportPlan.MaxSelectedFiles);
        await Assert.ThrowsAsync<InvalidDataException>(() => BiomeImportSource.PrepareAsync(plan, "",
            new MbinCompilerUpdates(new HttpClient()), _ => throw new InvalidOperationException(), cancellation: ct));
        plan.Mods.Single().Folders.Single(d => d.Count == 1).Selected = false;
        Assert.Equal(ImportPlan.MaxSelectedFiles, plan.SelectedCount);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Import_reads_only_selected_biomes_and_leaves_the_pak_intact(bool rooted)
    {
        using var folder = new TemporaryFolder();
        string path = folder.File("Older.pak");
        string prefix = rooted ? "/" : "";
        string tree = prefix + "MyMod/METADATA/SIMULATION/SOLARSYSTEM/BIOMES/Lush/Trees.EXML";
        byte[] xml = Encoding.UTF8.GetBytes("<Data>" + new string(' ', 70000) + "</Data>");
        byte[] data = MakePak(rooted, (tree, xml), (prefix + "MODELS/PLANETS/BIOMES/Bad.MBIN", new byte[1024]));
        data[^1] ^= 1; // corrupt the unselected model's checksum. its payload must never be read.
        File.WriteAllBytes(path, data);
        var ct = TestContext.Current.CancellationToken;
        var plan = ImportPlan.Scan(folder.Path, ct);
        var mod = Assert.Single(plan.Mods);
        Assert.Null(mod.Problem);
        Assert.Equal(2, mod.Folders.Count);
        Assert.Equal(1, plan.SelectedCount);
        using var source = await BiomeImportSource.PrepareAsync(plan, "", new MbinCompilerUpdates(new HttpClient()),
            _ => throw new InvalidOperationException(), cancellation: ct);
        string file = Assert.Single(BiomeFolderImport.ListFiles(source.Folder));
        Assert.Equal(Path.Combine(source.Folder, "BIOMES", "Lush", "Trees.EXML"), file);
        Assert.Equal(xml, File.ReadAllBytes(file));
        Assert.Equal(data, File.ReadAllBytes(path));
    }

    [Fact]
    public void Reads_multiple_manifest_blocks_and_raw_blocks()
    {
        using var folder = new TemporaryFolder();
        string path = folder.File("Large.pak");
        var files = Enumerable.Range(0, 3500).Select(i => ($"BIOMES/FOREST/Tree{i}.MBIN", new byte[] { 5 })).ToList();
        byte[] random = new byte[65537];
        new Random(15).NextBytes(random);
        files.Add(("BIOMES/Large.MBIN", random));
        File.WriteAllBytes(path, MakePak(false, files.ToArray()));
        using var archive = IImportPak.Open(path, TestContext.Current.CancellationToken);
        Assert.Equal(files.Count, archive.FileNames.Count);
        Assert.Equal(random, archive.ReadFile("BIOMES/Large.MBIN"));
    }

    [Theory]
    [InlineData("/../BIOMES/Bad.MXML")]
    [InlineData("//server/BIOMES/Bad.MXML")]
    [InlineData("/C:/BIOMES/Bad.MXML")]
    [InlineData("/BIOMES/../Bad.MXML")]
    [InlineData("/BIOMES/Good.MXML")]
    public void Invalid_paths_and_duplicates_discard_the_whole_mod(string invalid)
    {
        using var folder = new TemporaryFolder();
        File.WriteAllBytes(folder.File("Unsafe.pak"), MakePak(true, ("/BIOMES/Good.MXML", [1]), (invalid, [2])));
        var mod = Assert.Single(ImportPlan.Scan(folder.Path, TestContext.Current.CancellationToken).Mods);
        Assert.NotNull(mod.Problem);
        Assert.Empty(mod.Folders);
    }

    [Theory]
    [InlineData(8)]  // unsupported compression
    [InlineData(12)] // table past eof
    [InlineData(20)] // excess files
    [InlineData(24)] // block size
    [InlineData(28)] // unsupported flags
    [InlineData(48)] // index into block sizes
    [InlineData(52)] // oversized manifest
    [InlineData(57)] // 40-bit offset
    [InlineData(92)] // truncated manifest block
    public void Damaged_archives_are_reported_beside_other_mods(int field)
    {
        using var folder = new TemporaryFolder();
        byte[] data = MakePak(false, ("BIOMES/A.MXML", [1, 2]));
        File.WriteAllBytes(folder.File("Good.pak"), data);
        data[field] = 0x7f;
        File.WriteAllBytes(folder.File("Bad.pak"), data);
        var plan = ImportPlan.Scan(folder.Path, TestContext.Current.CancellationToken);
        Assert.NotNull(plan.Mods.Single(m => m.Name == "Bad.pak").Problem);
        Assert.Equal(1, plan.SelectedCount);
    }

    // generate small archives from scratch. psarc numbers are big-endian, with five-byte sizes and offsets.
    private static byte[] MakePak(bool rooted, params (string Name, byte[] Contents)[] files)
    {
        byte[] names = Encoding.UTF8.GetBytes(string.Join('\n', files.Select(f => f.Name)));
        byte[][] data = [names, .. files.Select(f => f.Contents)];
        const int block = 65536;
        int blocks = data.Sum(f => (f.Length + block - 1) / block);
        byte[] table = new byte[32 + 30 * data.Length + 2 * blocks];
        void Write(int at, int value) => BinaryPrimitives.WriteInt32BigEndian(table.AsSpan(at), value);
        "PSAR"u8.CopyTo(table);
        Write(4, 0x10004);
        "zlib"u8.CopyTo(table.AsSpan(8));
        Write(12, table.Length);
        Write(16, 30);
        Write(20, data.Length);
        Write(24, block);
        Write(28, rooted ? 2 : 0);
        using var body = new MemoryStream();
        int index = 0;
        for (int i = 0; i < data.Length; i++)
        {
            int row = 32 + 30 * i;
            Write(row + 16, index);
            Write(row + 21, data[i].Length);
            Write(row + 26, table.Length + (int)body.Length);
            foreach (byte[] bytes in data[i].Chunk(block))
            {
                using var compressed = new MemoryStream();
                using (var zip = new ZLibStream(compressed, CompressionLevel.Fastest, leaveOpen: true))
                {
                    zip.Write(bytes);
                }
                byte[] stored = compressed.Length < bytes.Length ? compressed.ToArray() : bytes;
                BinaryPrimitives.WriteUInt16BigEndian(table.AsSpan(32 + data.Length * 30 + index++ * 2), (ushort)(stored.Length % block));
                body.Write(stored);
            }
        }
        return [.. table, .. body.ToArray()];
    }
}
