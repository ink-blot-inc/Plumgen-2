namespace Plumgen.GameFiles.Paks;

/// <summary>mod imports can come from older releases of the game, unlike the installed pcbanks files.</summary>
internal interface IImportPak : IDisposable
{
    IReadOnlyCollection<string> FileNames { get; }
    long SizeOf(string name);
    byte[] ReadFile(string name);

    static IImportPak Open(string path, CancellationToken cancellation)
    {
        using var input = File.OpenRead(path);
        Span<byte> magic = stackalloc byte[5];
        if (input.ReadAtLeast(magic, magic.Length, throwOnEndOfStream: false) == magic.Length)
        {
            if (magic.SequenceEqual("HGPAK"u8))
            {
                return HgPakFile.Open(path);
            }
            if (magic.StartsWith("PSAR"u8))
            {
                return new PsarcFile(path, cancellation);
            }
            if (magic.StartsWith("PK\x03\x04"u8) || magic.StartsWith("Rar!"u8) || magic.StartsWith("7z"u8))
            {
                throw new InvalidDataException("Extract the download first, then put the .pak or mod folder in Imports.");
            }
        }
        throw new InvalidDataException("Unrecognized PAK format. Try a PC HGPAK or PSARC file, or import the unpacked mod folder.");
    }
}
