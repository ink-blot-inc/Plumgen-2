using Plumgen.Core.Biomes;
using Plumgen.Core.Editing;

namespace Plumgen.Core.Tests.Editing;

public class PropAttributeTests
{
    private static readonly Prop Rock = new()
    {
        ModelPath = "MODELS/PLANETS/BIOMES/BARREN/ROCKS/LARGEROCK.SCENE.MBIN",
        Placement = "ROCKCLUMP",
        MaxScale = 1.5,
        MaxAngle = 40,
        CreaturesCanEat = false,
        TemplateCategory = PropCategory.Landmarks,
    };

    private static PropAttribute Attribute(string name) => PropAttribute.All.Single(a => a.Name == name);

    [Fact]
    public void Lists_all_26_attributes_in_the_Python_apps_order()
    {
        Assert.Equal(26, PropAttribute.All.Count);
        Assert.Equal(["Type", "Filename", "Placement", "MinHeight"], PropAttribute.All.Take(4).Select(a => a.Name));
        Assert.Equal(["DrawDistance", "TotalCountInTemplate"], PropAttribute.All.TakeLast(2).Select(a => a.Name));
        Assert.All(PropAttribute.All, a => Assert.StartsWith(a.Name, a.Description));
    }

    [Fact]
    public void Shows_values_as_text()
    {
        Assert.Equal("1.5", Attribute("MaxScale").ValueText(Rock));
        Assert.Equal("40", Attribute("MaxAngle").ValueText(Rock));
        Assert.Equal("FALSE", Attribute("CreaturesCanEat").ValueText(Rock));
        Assert.Equal("Instanced", Attribute("Type").ValueText(Rock));
        Assert.Equal("ROCKCLUMP", Attribute("Placement").ValueText(Rock));
        Assert.Equal("Landmarks", Attribute("DrawDistance").ValueText(Rock));
        Assert.Equal("0", Attribute("TotalCountInTemplate").ValueText(Rock));
    }

    [Theory]
    [InlineData("MaxScale", "2.25", "2.25")]
    [InlineData("MaxScale", "4*2", "8")]          // multiplies
    [InlineData("MaxScale", "0.5*3", "1.5")]
    [InlineData("MaxAngle", "-128", "-128")]
    [InlineData("MaxAngle", " 60 ", "60")]         // spaces around are ignored
    [InlineData("CreaturesCanEat", "TRUE", "TRUE")]
    [InlineData("CreaturesCanEat", "true", "TRUE")]
    [InlineData("Type", "Single", "Single")]
    public void A_valid_value_changes_only_that_attribute(string name, string typed, string expected)
    {
        AttributeEdit edit = Attribute(name).Apply(Rock, typed);

        Assert.Null(edit.Error);
        Assert.NotNull(edit.Changed);
        Assert.Equal(expected, Attribute(name).ValueText(edit.Changed));
        Assert.Equal(Rock.ModelPath, edit.Changed.ModelPath);
    }

    [Theory]
    [InlineData("MaxAngle", "0.5", "must be a whole number")]
    [InlineData("MaxAngle", "2.0", "must be a whole number")]
    [InlineData("MaxScale", "big", "must be a number")]
    [InlineData("MaxScale", "1,5", "can only contain")]
    [InlineData("MaxScale", "1 * 5", "can only contain")]
    [InlineData("CreaturesCanEat", "yes", "must be TRUE or FALSE")]
    [InlineData("Type", "Double", "must be 'Instanced' or 'Single'")]
    [InlineData("Type", "1", "must be 'Instanced' or 'Single'")]
    [InlineData("Placement", "GRASS", "can't be edited in the value box")]
    [InlineData("DrawDistance", "Objects", "can't be edited in the value box")]
    public void An_invalid_value_says_why_and_changes_nothing(string name, string typed, string reason)
    {
        AttributeEdit edit = Attribute(name).Apply(Rock, typed);

        Assert.Null(edit.Changed);
        Assert.Contains(reason, edit.Error);
    }
}
