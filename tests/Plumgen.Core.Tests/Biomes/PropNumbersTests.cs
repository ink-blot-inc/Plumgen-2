using Plumgen.Core.Biomes;
using Plumgen.Core.Editing;

namespace Plumgen.Core.Tests.Biomes;

/// <summary>props' numbers have at most 5 decimal places.</summary>
public class PropNumbersTests
{
    [Theory]
    [InlineData(1.000007325, 1.00001)]
    [InlineData(1.03205943, 1.03206)]
    [InlineData(0.6000000000000001, 0.6)]
    [InlineData(-0.123456, -0.12346)]
    [InlineData(0.000015, 0.00002)] // halves round away from zero
    [InlineData(128, 128)]
    [InlineData(0, 0)]
    [InlineData(0.000003, 0.000003)] // rounding would make it 0, which would turn the setting off: kept
    public void Numbers_are_rounded_to_5_decimals(double value, double rounded)
    {
        Assert.Equal(rounded, PropNumbers.Round(value));
    }

    [Fact]
    public void A_prop_keeps_its_numbers_rounded_however_they_are_set()
    {
        var prop = new Prop { ModelPath = "MODELS/A.SCENE.MBIN", Placement = "FLORACLUMP", MaxScale = 1.000007325 };

        Prop changed = prop with { Coverage = 0.1 * 3 };

        Assert.Equal(1.00001, prop.MaxScale);
        Assert.Equal(0.3, changed.Coverage);
    }

    [Fact]
    public void A_typed_product_shows_its_rounded_value()
    {
        AttributeEdit edit = PropAttribute.All.Single(attribute => attribute.Name == "MaxScale").Apply(
            new Prop { ModelPath = "MODELS/A.SCENE.MBIN", Placement = "FLORACLUMP" }, "0.2*3");

        Assert.Equal(0.6, edit.Changed!.MaxScale);
        Assert.Equal("0.6", edit.BoxText);
    }
}
