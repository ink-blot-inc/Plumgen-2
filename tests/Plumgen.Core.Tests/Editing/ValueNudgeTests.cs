using Plumgen.Core.Editing;

namespace Plumgen.Core.Tests.Editing;

public class ValueNudgeTests
{
    [Theory]
    [InlineData("3", "4", "2")]
    [InlineData("-1", "0", "-2")]
    [InlineData("0.25", "0.26", "0.24")]
    [InlineData("1.5", "1.6", "1.4")]
    [InlineData("2.0", "2.1", "1.9")]      // a trailing decimal keeps the increment at one tenth.
    [InlineData("0.086", "0.087", "0.085")]
    [InlineData("TRUE", "TRUE", "FALSE")]
    [InlineData("false", "TRUE", "FALSE")]
    public void Changes_the_value_by_one_step(string text, string up, string down)
    {
        Assert.Equal(up, ValueNudge.Up(text).NewText);
        Assert.Equal(down, ValueNudge.Down(text).NewText);
    }

    [Theory]
    [InlineData("", "Select an attribute")]
    [InlineData("Instanced", "only work on numbers")]
    public void Explains_when_it_cant(string text, string explanation)
    {
        NudgeResult result = ValueNudge.Up(text);

        Assert.Null(result.NewText);
        Assert.Contains(explanation, result.Explanation);
    }
}
