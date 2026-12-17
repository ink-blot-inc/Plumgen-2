using System.Buffers.Binary;
using System.Text;
using ZstdSharp;

namespace Plumgen.GameFiles.Paks;

/// <summary>reads pc hgpak archives using the layout documented by hgpaktool 1.1.3.</summary>
/// <remarks>
/// <para>the format: a header, a table of the files (where each starts and how long it is), then the data. file 0 is
/// the list of the other files' names. the data is one long stream cut into 64 kb chunks, each compressed with zstd
/// (or stored as it is when compressing didn't make it smaller); a file can start in one chunk and end in another.</para>
/// <para>only the file list is read when opening; a file's chunks are read when it's extracted.</para>
/// </remarks>
public sealed class HgPakFile : IImportPak
{
    // the size of every chunk once decompressed (the last one included)
    private const int ChunkSize = 0x10000;
    private const int HeaderSize = 0x30;
    private const int FileEntrySize = 0x20;

    private readonly FileStream _stream;
    private readonly bool _compressed;
    private readonly long[] _chunkSizes = [];
    private readonly long[] _chunkOffsets = [];
    private readonly Dictionary<string, (long Offset, long Size)> _files = new(StringComparer.Ordinal);
    private readonly Decompressor _zstd = new();

    // the last chunk read (a file's chunks are read in order; small files often share one)
    private int _lastChunk = -1;
    private byte[] _lastChunkData = [];

    private HgPakFile(string path)
    {
        Path = path;
        _stream = File.OpenRead(path);
        try
        {
            Span<byte> header = stackalloc byte[HeaderSize];
            _stream.ReadExactly(header);
            if (!header[..5].SequenceEqual("HGPAK"u8))
            {
                throw new InvalidDataException($"{path} isn't one of the game's .pak files (no HGPAK header).");
            }
            long fileCount = Number(header, 0x10);
            long chunkCount = Number(header, 0x18);
            _compressed = header[0x20] != 0;
            long dataOffset = Number(header, 0x28);

            // check counts and offsets before allocating tables or seeking into the archive.
            if (fileCount is < 0 or > 1_000_000 || chunkCount is < 0 or > 1_000_000 ||
                dataOffset < 0 || dataOffset > _stream.Length ||
                HeaderSize + fileCount * FileEntrySize + (_compressed ? chunkCount * 8 : 0) >
                    (_compressed ? dataOffset : _stream.Length))
            {
                throw new InvalidDataException("The game archive has an invalid file table. Verify the game files and try again.");
            }

            // the table: (start, size) of each file. in a compressed pak a file's start is counted from the data's start
            var entries = new (long Start, long Size)[fileCount];
            byte[] table = new byte[fileCount * FileEntrySize];
            _stream.ReadExactly(table);
            for (int i = 0; i < fileCount; i++)
            {
                entries[i] = (Number(table, i * FileEntrySize + 0x10) - (_compressed ? dataOffset : 0), Number(table, i * FileEntrySize + 0x18));
            }

            if (_compressed)
            {
                byte[] sizes = new byte[chunkCount * 8];
                _stream.ReadExactly(sizes);
                _chunkSizes = new long[chunkCount];
                _chunkOffsets = new long[chunkCount];
                long offset = dataOffset;
                for (int i = 0; i < chunkCount; i++)
                {
                    _chunkSizes[i] = Number(sizes, i * 8);
                    if (_chunkSizes[i] is <= 0 or > ChunkSize || _chunkSizes[i] > _stream.Length - offset)
                    {
                        throw new InvalidDataException("The game archive has an invalid chunk size.");
                    }
                    _chunkOffsets[i] = offset;
                    offset += RoundUpTo16(_chunkSizes[i]); // each chunk starts on a 16-byte boundary
                }
            }

            // file 0: the names of the others, one per line ("\r\n")
            if (fileCount > 0)
            {
                if (entries[0].Size > 64L * 1024 * 1024)
                {
                    throw new InvalidDataException("The file list in this archive is too large.");
                }
                string names = Encoding.UTF8.GetString(Read(entries[0].Start, entries[0].Size));
                string[] lines = names.TrimEnd('\r', '\n').Split("\r\n", (int)fileCount);
                for (int i = 0; i < lines.Length && i + 1 < fileCount; i++)
                {
                    if (lines[i].Length > 0)
                    {
                        _files[lines[i]] = entries[i + 1];
                    }
                }
            }
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    /// <summary>opens <paramref name="path"/> and reads its list of files.</summary>
    /// <exception cref="InvalidDataException">it isn't a .pak file of this kind.</exception>
    public static HgPakFile Open(string path) => new(path);

    public string Path { get; }

    /// <summary>entry paths as stored in the archive.</summary>
    public IReadOnlyCollection<string> FileNames => _files.Keys;
    long IImportPak.SizeOf(string name) => _files.TryGetValue(name, out var file) ? file.Size
        : throw new InvalidDataException("The archive changed. Review the folders again.");

    /// <summary>the file's bytes.</summary>
    /// <exception cref="FileNotFoundException">the pak has no such file.</exception>
    public byte[] ReadFile(string name) =>
        _files.TryGetValue(name, out var file)
            ? Read(file.Offset, file.Size)
            : throw new FileNotFoundException($"{name} isn't in {Path}.");

    /// <summary>
    /// extracts available files under <paramref name="folder"/> at their original relative paths. returns the number
    /// written.
    /// </summary>
    public int Extract(IEnumerable<string> names, string folder)
    {
        int extracted = 0;
        foreach (string name in names.Distinct(StringComparer.Ordinal).Where(_files.ContainsKey))
        {
            string target = Export.SafePaths.Inside(folder, name); // names from the archive: stay inside the folder
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(target)!);
            File.WriteAllBytes(target, ReadFile(name));
            extracted++;
        }
        return extracted;
    }

    public void Dispose()
    {
        _zstd.Dispose();
        _stream.Dispose();
    }

    // size bytes from start (in a compressed pak: of the decompressed stream)
    private byte[] Read(long start, long size)
    {
        long limit = _compressed ? _chunkSizes.Length * (long)ChunkSize : _stream.Length;
        if (start < 0 || size < 0 || start > limit || size > limit - start || size > 256L * 1024 * 1024)
        {
            throw new InvalidDataException("A file in the game archive is too large or outside the archive.");
        }
        byte[] data = new byte[size];
        if (!_compressed)
        {
            _stream.Position = start;
            _stream.ReadExactly(data);
            return data;
        }
        long done = 0;
        while (done < size)
        {
            long at = start + done;
            byte[] chunk = Chunk((int)(at / ChunkSize));
            int inChunk = (int)(at % ChunkSize);
            int count = (int)Math.Min(size - done, chunk.Length - inChunk);
            if (count <= 0)
            {
                throw new InvalidDataException($"A file in {Path} goes past the end of its data.");
            }
            Array.Copy(chunk, inChunk, data, done, count);
            done += count;
        }
        return data;
    }

    private byte[] Chunk(int index)
    {
        if (index == _lastChunk)
        {
            return _lastChunkData;
        }
        if (index >= _chunkSizes.Length)
        {
            throw new InvalidDataException($"A file in {Path} goes past its last chunk.");
        }
        byte[] stored = new byte[_chunkSizes[index]];
        _stream.Position = _chunkOffsets[index];
        _stream.ReadExactly(stored);
        _lastChunkData = Decompress(stored, index);
        _lastChunk = index;
        return _lastChunkData;
    }

    private byte[] Decompress(byte[] stored, int index)
    {
        try
        {
            return _zstd.Unwrap(stored, ChunkSize).ToArray();
        }
        catch (ZstdException) when (stored.Length == ChunkSize)
        {
            return stored; // a chunk that didn't get smaller is stored as it is
        }
        catch (ZstdException e)
        {
            throw new InvalidDataException($"Chunk {index} of {Path} couldn't be decompressed: {e.Message}", e);
        }
    }

    private static long Number(ReadOnlySpan<byte> bytes, int at) => (long)BinaryPrimitives.ReadUInt64LittleEndian(bytes[at..]);

    private static long RoundUpTo16(long value) => (value + 0xF) & ~0xFL;
}
