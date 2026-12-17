using System.Text.Json;
using Plumgen.Core.Biomes;
using Plumgen.GameFiles.Presets;

namespace Plumgen.GameFiles.Tests.Tags;

/// <summary>checks tags and generated names against the reference results for every bundled preset.</summary>
public class BiomeTagsTests
{
    public static TheoryData<int> Cases()
    {
        var cases = new TheoryData<int>();
        for (int i = 0; i < Expected().GetArrayLength(); i++)
        {
            cases.Add(i);
        }
        return cases;
    }

    private static JsonElement Expected() =>
        JsonDocument.Parse(File.ReadAllText(TestData.PathOf("Tags", "expected-tags.json"))).RootElement;

    [Theory]
    [MemberData(nameof(Cases))]
    public void Same_tags_and_Auto_Rename_names_as_the_Python_app(int index)
    {
        JsonElement expected = Expected()[index];
        Biome biome = BiomePresetFile.Load(RepoFiles.PathOf("Content", "_Presets", expected.GetProperty("preset").GetString()!));
        biome.Name = expected.GetProperty("name").GetString()!;

        Assert.Equal(expected.GetProperty("tags").EnumerateArray().Select(tag => tag.GetString()), BiomeTags.Of(biome));
        Assert.Equal(expected.GetProperty("short_name").GetString(), BiomeTags.ShortName(biome));
    }
}
