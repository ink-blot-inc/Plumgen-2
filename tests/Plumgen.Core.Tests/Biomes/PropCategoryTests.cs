using Plumgen.Core.Biomes;

namespace Plumgen.Core.Tests.Biomes;

public class PropCategoryTests
{
    [Fact]
    public void Names_match_the_games_xml_in_the_games_order()
    {
        // the game's biome objects files list the categories in this order, with exactly these names.
        string[] namesInGameFiles = ["DistantObjects", "Landmarks", "Objects", "DetailObjects"];

        Assert.Equal(namesInGameFiles, Enum.GetNames<PropCategory>());
    }
}
