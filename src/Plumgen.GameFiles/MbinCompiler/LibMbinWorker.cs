using System.Reflection;
using System.Text;

namespace Plumgen.GameFiles.MbinCompiler;

/// <summary>private binary pipe. a positive length is mxml, a negative length is mbin.
/// no mod-supplied paths, assembly names or command lines cross the pipe.</summary>
public static class LibMbinWorker
{
    internal const int Limit = 64 * 1024 * 1024;
    internal const int WrongSchema = -1;

    public static int Run(string version)
    {
        try
        {
            using var input = new BinaryReader(Console.OpenStandardInput());
            using var output = new BinaryWriter(Console.OpenStandardOutput());
            Console.SetOut(TextWriter.Null);
            var legacy = LegacyLibrary.ByVersion(version);
            var api = new Library(LibMbin.ReadVerified(version), legacy?.UsesExml == true, legacy?.NamedHeader == true);
            output.Write(1);
            output.Flush();
            while (true)
            {
                int length = input.ReadInt32();
                if (length == 0)
                {
                    return 0;
                }
                if (length is < -Limit or > Limit)
                {
                    return 1;
                }
                byte[] bytes = input.ReadBytes(Math.Abs(length));
                if (bytes.Length != Math.Abs(length))
                {
                    return 1;
                }
                try
                {
                    byte[]? result = length < 0 ? api.Decompile(bytes) : api.Compile(bytes);
                    if (result is null)
                    {
                        output.Write(WrongSchema);
                    }
                    else if (result.Length is > 0 and <= Limit)
                    {
                        output.Write(result.Length);
                        output.Write(result);
                    }
                    else
                    {
                        output.Write(0);
                    }
                }
                catch (Exception e) when (e is TargetInvocationException or InvalidDataException or ArgumentException)
                {
                    output.Write(0);
                }
                output.Flush();
            }
        }
        catch (Exception)
        {
            // a library with an incompatible api must fail the handshake.
            return 1;
        }
    }

    // the app ships untrimmed. binding the public api in the worker lets an older
    // assembly run without redirecting the editor's dependencies or probing mod folders.
#pragma warning disable IL2026, IL2075, IL2077, IL2080
    internal sealed class Library
    {
        private readonly Type _mbin;
        private readonly Type _header;
        private readonly MethodInfo _lookup;
        private readonly MethodInfo _read;
        private readonly MethodInfo _write;
        private readonly MethodInfo _defaults;

        private readonly bool _namedHeader;

        internal Library(byte[] verifiedBytes, bool usesExml, bool namedHeader = false)
        {
            Assembly assembly = Assembly.Load(verifiedBytes);
            if (assembly.GetName().Name != "libMBIN")
            {
                throw new InvalidDataException();
            }
            _mbin = assembly.GetType("libMBIN.MBINFile", true)!;
            _header = assembly.GetType("libMBIN.MBINHeader", true)!;
            Type template = assembly.GetType("libMBIN.NMSTemplate", true)!;
            Type xml = assembly.GetType(usesExml ? "libMBIN.EXmlFile" : "libMBIN.MXmlFile", true)!;
            _namedHeader = namedHeader;
            _lookup = template.GetMethod("GetTemplateType", [namedHeader ? typeof(string) : typeof(uint)]) ?? throw new InvalidDataException();
            _read = xml.GetMethod("ReadTemplateFromStream", [typeof(Stream)]) ?? throw new InvalidDataException();
            _write = xml.GetMethod("WriteTemplate", [template]) ?? throw new InvalidDataException();
            _defaults = _header.GetMethod("SetDefaults") ?? throw new InvalidDataException();
            if (_mbin.GetConstructor([typeof(Stream), typeof(bool)]) is null || _mbin.GetField("Header") is null ||
                new[] { "Load", "Save", "GetData", "SetData" }.Any(name => _mbin.GetMethod(name) is null))
            {
                throw new InvalidDataException();
            }
        }

        internal byte[]? Decompile(byte[] bytes)
        {
            MbinSignature signature = MbinSignature.Read(bytes);
            if (signature.NamedHeader != _namedHeader || (_namedHeader && signature.Template is null))
            {
                return null;
            }
            Type? type = (Type?)_lookup.Invoke(null, [_namedHeader ? signature.Template : signature.NameHash]);
            object? attribute = type?.GetCustomAttributes(false).FirstOrDefault(a => a.GetType().FullName == "libMBIN.NMSAttribute");
            if (attribute is null || attribute.GetType().GetProperty("GUID")?.GetValue(attribute) is not ulong guid ||
                guid != signature.Guid || attribute.GetType().GetProperty("Broken")?.GetValue(attribute) is true)
            {
                return null;
            }
            using var stream = new MemoryStream(bytes);
            using var file = (IDisposable)Activator.CreateInstance(_mbin, stream, true)!;
            if (_mbin.GetMethod("Load")!.Invoke(file, null) is not true)
            {
                throw new InvalidDataException();
            }
            object? data = _mbin.GetMethod("GetData")!.Invoke(file, null);
            if (data?.GetType() != type || data is null)
            {
                throw new InvalidDataException();
            }
            return Encoding.UTF8.GetBytes((string)_write.Invoke(null, [data])!);
        }

        internal byte[] Compile(byte[] bytes)
        {
            using var source = new MemoryStream(bytes);
            object data = _read.Invoke(null, [source]) ?? throw new InvalidDataException();
            using var stream = new MemoryStream();
            using var file = (IDisposable)Activator.CreateInstance(_mbin, stream, true)!;
            object header = Activator.CreateInstance(_header)!;
            _defaults.Invoke(header, [data.GetType(), Type.Missing]);
            _mbin.GetField("Header")!.SetValue(file, header);
            _mbin.GetMethod("SetData")!.Invoke(file, [data]);
            if (_mbin.GetMethod("Save")!.Invoke(file, null) is not true)
            {
                throw new InvalidDataException();
            }
            return stream.ToArray();
        }
    }
#pragma warning restore IL2026, IL2075, IL2077, IL2080
}

internal readonly record struct MbinSignature(uint NameHash, ulong Guid, string? Stamp, ushort Format = 3300)
{
    public bool NamedHeader => Format != 3300;
    public string? Template => NameHash switch
    {
        0xA5E5246F => "GcExternalObjectList",
        0x79FEF5EB => "GcBiomeData",
        0xD7B3E587 => "GcBiomeFileList",
        _ => null
    };

    public static MbinSignature Read(ReadOnlySpan<byte> data)
    {
        if (data.Length >= 32 && BitConverter.ToUInt64(data) is 0xCCCCCCCCCCCCCCCC or 0xDDDDDDDDDDDDDDDD &&
            BitConverter.ToUInt16(data[8..]) == 3300 && BitConverter.ToUInt64(data[16..]) != 0)
        {
            return new(BitConverter.ToUInt32(data[12..]), BitConverter.ToUInt64(data[16..]),
                BitConverter.ToUInt16(data[10..]) == 4 ? Version(data[24..]) : null);
        }
        // older mbins store the template name at byte 24, with the body starting at 96.
        if (data.Length >= 96 && BitConverter.ToUInt32(data) is 0xCCCCCCCC or 0xDDDDDDDD &&
            (BitConverter.ToUInt16(data[4..]), BitConverter.ToUInt16(data[6..])) is (2500, 0 or 2) or (3250, 0))
        {
            var field = data.Slice(24, 64);
            int end = field.IndexOf((byte)0);
            if (end > 0)
            {
                var name = field[..end];
                uint hash = name.SequenceEqual("cGcExternalObjectList"u8) ? 0xA5E5246F :
                    name.SequenceEqual("cGcBiomeData"u8) ? 0x79FEF5EB :
                    name.SequenceEqual("cGcBiomeFileList"u8) ? 0xD7B3E587 : 0u;
                ushort format = BitConverter.ToUInt16(data[4..]);
                return new(hash, BitConverter.ToUInt64(data[16..]),
                    data[6] == 2 || format == 3250 ? Version(data[12..]) : null, format);
            }
        }
        throw new InvalidDataException("Unsupported or damaged MBIN header. Try importing decompiled MXML or EXML.");
    }

    private static string? Version(ReadOnlySpan<byte> v) => v[0] == 0 ? null :
        $"v{v[0]}.{v[1]:00}.{v[2]}" + (v[3] > 0 ? $"-pre{v[3]}" : "");
}
