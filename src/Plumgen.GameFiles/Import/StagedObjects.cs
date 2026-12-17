using System.IO.Compression;
using System.Xml;
using System.Xml.Linq;
using Plumgen.GameFiles.MbinCompiler;

namespace Plumgen.GameFiles.Import;

// reserve this extension for object lists converted during staging. ignore files with this extension in incoming
// mods.
internal static class StagedObjects
{
    internal const string Extension = ".pgobj";

    internal static bool IsPacked(string file) => file.EndsWith(Extension, StringComparison.Ordinal);

    internal static string DisplayPath(string file) => IsPacked(file) ? Path.ChangeExtension(file, ".MBIN") : file;

    internal static byte[] Pack(byte[] xml)
    {
        using var buffer = new MemoryStream();
        buffer.Write(BitConverter.GetBytes(xml.Length));
        using (var compressor = new BrotliStream(buffer, CompressionLevel.Fastest, leaveOpen: true))
        {
            compressor.Write(xml);
        }
        return buffer.ToArray();
    }

    internal static XDocument Read(string file)
    {
        using var input = File.OpenRead(file);
        Span<byte> header = stackalloc byte[4];
        input.ReadExactly(header);
        int length = BitConverter.ToInt32(header);
        if (length is <= 0 or > LibMbinWorker.Limit || input.Length > LibMbinWorker.Limit)
        {
            throw Invalid();
        }
        using var decoder = new BrotliStream(input, CompressionMode.Decompress);
        using var bounded = new BoundedStream(decoder, length);
        try
        {
            return GameXml.Load(bounded);
        }
        catch (XmlException e)
        {
            throw new InvalidDataException($"{Path.GetFileName(DisplayPath(file))} isn't valid XML: {e.Message}", e);
        }
    }

    // let the xml reader pull small chunks directly. never allocate a file-sized
    // byte buffer or utf-16 string for every parallel object list.
    private sealed class BoundedStream(Stream source, int remaining) : Stream
    {
        public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

        public override int Read(Span<byte> buffer)
        {
            if (buffer.IsEmpty)
            {
                return 0;
            }
            int read = source.Read(buffer[..Math.Min(buffer.Length, remaining + 1)]);
            if (read > remaining || (read == 0 && remaining != 0))
            {
                throw Invalid();
            }
            remaining -= read;
            return read;
        }

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    private static InvalidDataException Invalid() => new("The temporary object list has an invalid size. Try importing again.");
}
