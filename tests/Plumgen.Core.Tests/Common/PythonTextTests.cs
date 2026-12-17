using Plumgen.Core.Common;

namespace Plumgen.Core.Tests.Common;

public class PythonTextTests
{
    [Theory] // (the expected texts: what python 3.13 prints for format(value, 'g'))
    [InlineData(0.0015, "0.0015")]
    [InlineData(3.0, "3")]
    [InlineData(1e-05, "1e-05")]
    [InlineData(1234567.0, "1.23457e+06")]
    [InlineData(0.001, "0.001")]
    [InlineData(123456.0, "123456")]
    [InlineData(0.30000000000000004, "0.3")]
    [InlineData(2.5, "2.5")]
    [InlineData(0.00012345678, "0.000123457")]
    [InlineData(999999.5, "1e+06")]
    [InlineData(-0.5, "-0.5")]
    [InlineData(0.0, "0")]
    public void FormatG_is_Pythons_g_format(double value, string expected) => Assert.Equal(expected, PythonText.FormatG(value));

    [Fact]
    public void Sum_adds_like_Python_without_rounding_errors_adding_up()
    {
        Assert.Equal(1.0, PythonText.Sum(Enumerable.Repeat(0.1, 10)));
        Assert.NotEqual(1.0, Enumerable.Repeat(0.1, 10).Aggregate((a, b) => a + b)); // plain adding: 0.9999999999999999
    }

    // (expected values from python's round(); e.g. 0.35 is stored as 0.34999..., so python rounds it down)
    [Theory]
    [InlineData(2.675, 2, 2.67)]
    [InlineData(0.125, 2, 0.12)]
    [InlineData(0.375, 2, 0.38)]
    [InlineData(2.5, 0, 2.0)]
    [InlineData(3.5, 0, 4.0)]
    [InlineData(-2.5, 0, -2.0)]
    [InlineData(0.15, 1, 0.1)]
    [InlineData(0.25, 1, 0.2)]
    [InlineData(0.35, 1, 0.3)]
    [InlineData(102.33, 1, 102.3)]
    [InlineData(0.325, 2, 0.33)]
    [InlineData(1.005, 2, 1.0)]
    [InlineData(-1.45, 1, -1.4)]
    [InlineData(123.456, -1, 120.0)]
    [InlineData(1e-07, 2, 0.0)]
    [InlineData(17.5, 0, 18.0)]
    [InlineData(0.30000000000000004, 1, 0.3)]
    public void Round_is_Pythons_round(double value, int digits, double expected) => Assert.Equal(expected, PythonText.Round(value, digits));

    // reference strings use integer formatting for whole numbers.
    [Theory]
    [InlineData(0.5, "0.5")]
    [InlineData(128.0, "128")]
    [InlineData(-1.0, "-1")]
    [InlineData(-0.0, "0")]
    [InlineData(1e-05, "1e-05")]
    [InlineData(1.5e-05, "1.5e-05")]
    [InlineData(0.0001, "0.0001")]
    [InlineData(0.00012345, "0.00012345")]
    [InlineData(0.30000000000000004, "0.30000000000000004")]
    [InlineData(2.675, "2.675")]
    [InlineData(1234567.5, "1234567.5")]
    [InlineData(0.004, "0.004")]
    [InlineData(3e-07, "3e-07")]
    [InlineData(-2.5e-05, "-2.5e-05")]
    public void Repr_writes_numbers_like_the_Python_app_stores_them(double value, string expected) => Assert.Equal(expected, PythonText.Repr(value));
}
