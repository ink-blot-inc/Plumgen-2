using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using Plumgen.GameFiles.MbinCompiler;

namespace Plumgen.GameFiles.Paks;

/// <summary>read-only psarc 1.4 archives used by older pc mods. entry zero lists the other
/// entries in order. only that list and the selected files are decompressed.</summary>
internal sealed class PsarcFile : IImportPak
{
    private const int HeaderSize = 32;
    private const int EntrySize = 30;
    private const int BlockSize = 65536;
    private readonly FileStream _input;
    private readonly CancellationToken _cancellation;
    private readonly byte[] _sizes;
    private readonly byte[] _buffer = new byte[BlockSize];
    private readonly Dictionary<string, Entry> _files = new(StringComparer.Ordinal);
    private readonly record struct Entry(int FirstBlock, long Size, long Offset);

    public PsarcFile(string path, CancellationToken cancellation)
    {
        _cancellation = cancellation;
        _input = File.OpenRead(path);
        try
        {
            Span<byte> header = stackalloc byte[HeaderSize];
            _input.ReadExactly(header);
            if (!header[..4].SequenceEqual("PSAR"u8) || Number(header, 4) != 0x00010004 || !header[8..12].SequenceEqual("zlib"u8) ||
                Number(header, 16) != EntrySize || Number(header, 24) != BlockSize || (Number(header, 28) & ~3) != 0)
            {
                throw new InvalidDataException("This PSARC format isn't supported. Unpack the mod and import its BIOMES folder.");
            }
            int tableEnd = Number(header, 12);
            int count = Number(header, 20);
            if (count is < 1 or > 1_000_000 || tableEnd < HeaderSize + count * EntrySize || tableEnd > _input.Length)
            {
                throw InvalidIndex();
            }
            int sizeBytes = tableEnd - HeaderSize - count * EntrySize;
            if (sizeBytes > 2_000_000 || sizeBytes % 2 != 0)
            {
                throw InvalidIndex();
            }
            byte[] table = new byte[count * EntrySize];
            _input.ReadExactly(table);
            _sizes = new byte[sizeBytes];
            _input.ReadExactly(_sizes);

            Entry At(int index)
            {
                ReadOnlySpan<byte> row = table.AsSpan(index * EntrySize, EntrySize);
                var entry = new Entry(Number(row, 16), Wide(row, 20), Wide(row, 25));
                long blocks = (entry.Size + BlockSize - 1) / BlockSize;
                if (entry.FirstBlock < 0 || entry.FirstBlock + blocks > sizeBytes / 2 ||
                    (entry.Size != 0 && (entry.Offset < tableEnd || entry.Offset >= _input.Length)))
                {
                    throw InvalidIndex();
                }
                return entry;
            }

            bool rooted = (Number(header, 28) & 2) != 0;
            using var manifest = new MemoryStream(Read(At(0)));
            using var names = new StreamReader(manifest, new UTF8Encoding(false, true), detectEncodingFromByteOrderMarks: false);
            for (int i = 1; i < count; i++)
            {
                cancellation.ThrowIfCancellationRequested();
                string? name = names.ReadLine();
                // the absolute-path flag names the archive root. strip exactly one slash.
                if (rooted && name?.StartsWith('/') == true)
                {
                    name = name[1..];
                }
                if (string.IsNullOrEmpty(name) || name.Length > 1024 || !_files.TryAdd(name, At(i)))
                {
                    throw InvalidIndex();
                }
            }
            if (names.Peek() != -1)
            {
                throw InvalidIndex();
            }
        }
        catch (DecoderFallbackException e)
        {
            Dispose();
            throw new InvalidDataException("The PSARC file list isn't valid UTF-8.", e);
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public IReadOnlyCollection<string> FileNames => _files.Keys;
    public long SizeOf(string name) => Find(name).Size;
    public byte[] ReadFile(string name) => Read(Find(name));
    public void Dispose() => _input.Dispose();

    private Entry Find(string name) => _files.TryGetValue(name, out var entry) ? entry
        : throw new InvalidDataException("The archive changed. Review the folders again.");

    private byte[] Read(Entry entry)
    {
        if (entry.Size > LibMbinWorker.Limit)
        {
            throw new InvalidDataException("A file in the PSARC is larger than 64 MiB.");
        }
        _input.Position = entry.Offset;
        byte[] output = new byte[entry.Size];
        int index = entry.FirstBlock;
        for (int pos = 0; pos < output.Length; pos += BlockSize)
        {
            _cancellation.ThrowIfCancellationRequested();
            int stored = BinaryPrimitives.ReadUInt16BigEndian(_sizes.AsSpan(index++ * 2));
            int expected = Math.Min(BlockSize, output.Length - pos);
            Span<byte> target = output.AsSpan(pos, expected);
            if (stored == 0 || stored == expected)
            {
                // a full uncompressed block is too large for the two-byte length field.
                _input.ReadExactly(target);
                continue;
            }
            _input.ReadExactly(_buffer.AsSpan(0, stored));
            using var block = new MemoryStream(_buffer, 0, stored, writable: false);
            using var inflate = new ZLibStream(block, CompressionMode.Decompress);
            inflate.ReadExactly(target);
            if (inflate.ReadByte() != -1)
            {
                throw new InvalidDataException("A compressed PSARC block exceeds its declared size.");
            }
        }
        return output;
    }

    private static InvalidDataException InvalidIndex() => new("The PSARC file list is incomplete or invalid. Try a fresh copy of the mod.");
    private static int Number(ReadOnlySpan<byte> bytes, int at) => BinaryPrimitives.ReadInt32BigEndian(bytes[at..]);
    private static long Wide(ReadOnlySpan<byte> bytes, int at) =>
        ((long)bytes[at] << 32) | BinaryPrimitives.ReadUInt32BigEndian(bytes[(at + 1)..]);
}
