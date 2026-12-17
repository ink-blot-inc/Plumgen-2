using Plumgen.App.PlaceOnPlanets;
using Plumgen.Core.Planets;

namespace Plumgen.App.Tests.PlaceOnPlanets;

/// <summary>step 2's tile type rows show which biomes they hold, and biome files are shown without the common path.</summary>
public class TileTypeRowsTests
{
    [Fact]
    public void A_tile_type_row_previews_its_biomes()
    {
        var row = new TileTypeRow("Base", 1);
        for (int i = 1; i <= 10; i++)
        {
            row.ObjectFiles.Add($"METADATA/SIMULATION/SOLARSYSTEM/BIOMES/PLUMGENWORLDS/W{i:000}.MBIN");
        }

        var choice = new TileTypeChoice(row);

        Assert.Equal("Base 1", choice.Label);
        Assert.Equal("10 files", choice.CountText);
        Assert.Equal("W001, W002, W003, W004, W005, W006, W007, W008, ...", choice.Preview);
        Assert.StartsWith("PLUMGENWORLDS/W001\nPLUMGENWORLDS/W002", choice.AllFiles, StringComparison.Ordinal);
        Assert.Equal("(empty)", new TileTypeChoice(new TileTypeRow("Base2", 1)).Preview);
    }

    [Theory]
    [InlineData("METADATA/SIMULATION/SOLARSYSTEM/BIOMES/PLUMGENWORLDS/W001_LUSH.MBIN", "PLUMGENWORLDS/W001_LUSH", "W001_LUSH")]
    [InlineData(@"metadata\simulation\solarsystem\biomes\lush\lushobjectsfull.mbin", "lush/lushobjectsfull", "lushobjectsfull")]
    [InlineData("CUSTOMBIOMES/MINE/X.MBIN", "CUSTOMBIOMES/MINE/X", "X")]
    public void Biome_files_are_shown_without_the_path_every_biome_has(string file, string shortText, string name)
    {
        Assert.Equal(shortText, BiomeFileText.Short(file));
        Assert.Equal(name, BiomeFileText.Name(file));
    }
}
