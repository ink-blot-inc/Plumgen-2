using Plumgen.Core.Editing;

namespace Plumgen.Core.Tests.Editing;

public class BiomeNamesTests
{
    [Theory]
    [InlineData("  Biomes/My Mod/Biome 1 ", "Biomes/My Mod/Biome 1")]
    [InlineData("Biomes\\Lush_2-b", "Biomes\\Lush_2-b")]
    [InlineData("Biomes/Lush!?*:é", "Biomes/Lush")]
    [InlineData("!!!", "")]
    public void Clean_keeps_only_letters_digits_spaces_and_underscore_dash_slashes(string typed, string expected) =>
        Assert.Equal(expected, BiomeNames.Clean(typed));

    [Fact]
    public void A_copy_gets_the_first_free_name()
    {
        Assert.Equal("A_Copy", BiomeNames.CopyName("A", ["A"]));
        Assert.Equal("A_Copy_1", BiomeNames.CopyName("A", ["A", "A_Copy"]));
        Assert.Equal("A_Copy_2", BiomeNames.CopyName("A", ["A", "A_Copy", "A_Copy_1"]));
    }
}
