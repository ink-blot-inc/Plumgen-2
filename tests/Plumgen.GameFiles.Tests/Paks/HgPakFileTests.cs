using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Plumgen.GameFiles.Paks;

namespace Plumgen.GameFiles.Tests.Paks;

/// <summary>checks archive paths and extracted bytes against hgpaktool output for each test archive.</summary>
public class HgPakFileTests
{
    private static readonly Lazy<JsonElement> Expected = new(() =>
        JsonDocument.Parse(File.ReadAllText(TestData.PathOf("Paks", "expected-paks.json"))).RootElement);

    [Fact]
    public void Rejects_a_header_with_a_missing_file_table()
    {
        using var folder = new TemporaryFolder();
        byte[] header = new byte[48];
        "HGPAK"u8.CopyTo(header);
        header[16] = 1;
        string path = folder.File("incomplete.pak");
        File.WriteAllBytes(path, header);
        Assert.Throws<InvalidDataException>(() => HgPakFile.Open(path));
    }

    public static TheoryData<int> Cases()
    {
        var cases = new TheoryData<int>();
        for (int i = 0; i < Expected.Value.GetArrayLength(); i++)
        {
            cases.Add(i);
        }
        return cases;
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void Extracts_the_same_files_as_the_Python_app(int index)
    {
        JsonElement expected = Expected.Value[index];
        using var folder = new TemporaryFolder();
        using HgPakFile pak = HgPakFile.Open(TestData.PathOf("Paks", expected.GetProperty("pak").GetString()!));
        JsonElement options = expected.GetProperty("options");

        IEnumerable<string> names = pak.FileNames;
        if (options.TryGetProperty("filters", out JsonElement filters))
        {
            names = PakSelection.Matching(names, Strings(filters));
        }
        else if (options.TryGetProperty("directories", out JsonElement directories))
        {
            names = PakSelection.InFolders(names, Strings(directories));
        }
        else if (options.TryGetProperty("file_list", out JsonElement list))
        {
            names = Strings(list);
        }
        int extracted = pak.Extract(names, folder.Path);

        Assert.Equal(expected.GetProperty("listed").GetInt32(), pak.FileNames.Count);
        Assert.Equal(expected.GetProperty("count").GetInt32(), extracted);
        Dictionary<string, string> written = Directory.EnumerateFiles(folder.Path, "*", SearchOption.AllDirectories)
            .ToDictionary(path => Path.GetRelativePath(folder.Path, path).Replace('\\', '/'), path => Fingerprint(File.ReadAllBytes(path)));
        if (expected.TryGetProperty("files", out JsonElement files))
        {
            Dictionary<string, string> python = files.EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetString()!);
            Assert.Equal(python.Keys.Order(StringComparer.Ordinal), written.Keys.Order(StringComparer.Ordinal));
            Assert.All(python, file => Assert.True(file.Value == written[file.Key], $"{file.Key} differs from the Python app's"));
        }
        else
        {
            // paths in lower case: on windows ".../biomes/..." and ".../biomes/..." are one folder
            string lines = string.Concat(written.Select(file => (Path: file.Key.ToLowerInvariant(), Hash: file.Value))
                .OrderBy(file => file.Path, StringComparer.Ordinal).ThenBy(file => file.Hash, StringComparer.Ordinal)
                .Select(file => $"{file.Path} {file.Hash}\n"));
            Assert.Equal(expected.GetProperty("all").GetString(), Fingerprint(Encoding.UTF8.GetBytes(lines)));
        }
    }

    [Fact]
    public void A_file_that_isnt_a_pak_is_refused()
    {
        using var folder = new TemporaryFolder();
        string path = Path.Combine(folder.Path, "not.pak");
        File.WriteAllBytes(path, new byte[0x40]);

        Assert.Throws<InvalidDataException>(() => HgPakFile.Open(path));
    }

    [Theory]
    [InlineData("models/a/walker.scene.mbin", "*WALKER.scene*", true)]
    [InlineData("models/a/walker.scene.mbin", "walker.scene.mbin", false)]
    [InlineData("models/a/b.mbin", "models/a/?.mbin", true)]
    [InlineData("models/a/b[1].mbin", "models/a/b[1].mbin", true)]
    public void Wildcards_work_like_Pythons_fnmatch_on_Windows(string name, string pattern, bool matches) =>
        Assert.Equal(matches, PakSelection.Matching([name], [pattern]).Count == 1);

    private static string[] Strings(JsonElement array) => array.EnumerateArray().Select(e => e.GetString()!).ToArray();

    private static string Fingerprint(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes))[..16];
}
