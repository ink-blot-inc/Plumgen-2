using Plumgen.GameFiles.MbinCompiler;

namespace Plumgen.GameFiles.Import;

// xml imports and compressed mbin object lists have separate storage limits.
// both draw from the same free space on the temporary drive.
internal sealed class ImportBudget(Func<long> availableSpace)
{
    private const long MiB = 1024 * 1024;
    internal const long MaxBinaries = 3 * 1024 * MiB;
    internal const long MaxObjects = 16 * 1024 * MiB;
    internal const long MaxXml = 10 * 1024 * MiB;
    internal const long MaxPacked = 1024 * MiB;

    private long _binaries;
    private long _objects;
    private long _xml;
    private long _packed;
    private long _spaceUntilCheck;

    internal void Binary(long size) => Charge(ref _binaries, size, MaxBinaries, "3 GiB of unpacked MBINs");

    internal void Objects(long size, long binarySize)
    {
        // bound amplification even if a malformed binary repeats references to the same data.
        if (size > 32 * binarySize + 65536)
        {
            throw new InvalidDataException("This MBIN expands to an unusually large object list. Check the original file.");
        }
        Charge(ref _objects, size, MaxObjects, "16 GiB of converted object lists");
    }

    internal void Xml(long size)
    {
        Charge(ref _xml, size, MaxXml, "10 GiB of XML");
        CheckDiskSpace(size);
    }

    internal void Packed(long size)
    {
        Charge(ref _packed, size, MaxPacked, "1 GiB of compressed object lists");
        CheckDiskSpace(size);
    }

    private void CheckDiskSpace(long size)
    {
        // allow for filesystem allocation units. recheck periodically, including
        // before every large write, and leave room for the os and other apps.
        long allocation = (size + 4095) & ~4095L;
        if (_spaceUntilCheck < allocation)
        {
            long headroom = availableSpace() - 256 * MiB;
            if (headroom < allocation)
            {
                throw new IOException("Low disk space in the temporary folder. Free some space and try again.");
            }
            _spaceUntilCheck = Math.Min(headroom, 16 * MiB);
        }
        _spaceUntilCheck -= allocation;
    }

    private static void Charge(ref long used, long size, long limit, string description)
    {
        if (size is <= 0 or > LibMbinWorker.Limit)
        {
            throw new InvalidDataException("Each file must contain data and be at most 64 MiB.");
        }
        if (size > limit - used)
        {
            throw new InvalidDataException($"This import exceeds {description}. Select fewer folders and try again.");
        }
        used += size;
    }
}
