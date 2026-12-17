using System.Globalization;
using Plumgen.Core.Common;

namespace Plumgen.Core.Tests.Common;

/// <summary>
/// the expected numbers are what python 3.13 gives (random.random(seed): random() x3, randint(1, 100) x5,
/// choice("abcdefghij") x4, choices("abc", weights=[1, 0, 9]) x4, uniform(2.5, 7.0), choices("xyz") x3,
/// getrandbits(32), randint(0, 2**33)).
/// </summary>
public class PythonRandomTests
{
    [Theory]
    [InlineData(0L, "0.8444218515250481 0.7579544029403025 0.420571580830845", "34 66 63 52 39", "HFJD", "cccc", "3.6272785361309827", "zzz", 3874773259L, 4926161705L)]
    [InlineData(1L, "0.13436424411240122 0.8474337369372327 0.763774618976614", "33 16 64 98 58", "HGDB", "cccc", "5.952209331165829", "zxz", 2538984641L, 4059906722L)]
    [InlineData(42L, "0.6394267984578837 0.025010755222666936 0.27502931836911926", "29 18 95 14 87", "IBJG", "aacc", "5.025602783223759", "zzy", 1929338154L, 6825844140L)]
    [InlineData(123456789L, "0.6414006161858726 0.5421892680969495 0.9931750662832721", "78 51 39 89 60", "GIFG", "cccc", "3.720986122275192", "xzx", 3693998944L, 7212031267L)]
    [InlineData(1099511627783L, "0.6137037779936511 0.8149162973309487 0.9450115087592873", "74 91 61 33 79", "CIGI", "cccc", "3.514360281013411", "zzx", 3165995623L, 2456062640L)]
    public void Gives_the_same_numbers_as_Python(long seed, string doubles, string ints, string choices, string weighted,
        string uniform, string unweighted, long bits32, long bigInt)
    {
        var random = new PythonRandom(seed);

        Assert.Equal(doubles, string.Join(' ', Enumerable.Range(0, 3).Select(_ => random.NextDouble().ToString("R", CultureInfo.InvariantCulture))));
        Assert.Equal(ints, string.Join(' ', Enumerable.Range(0, 5).Select(_ => random.RandInt(1, 100))));
        Assert.Equal(choices, string.Concat(Enumerable.Range(0, 4).Select(_ => random.Choice("ABCDEFGHIJ".ToCharArray()))));
        Assert.Equal(weighted, string.Concat(Enumerable.Range(0, 4).Select(_ => random.Choices("abc".ToCharArray(), [1, 0, 9]))));
        Assert.Equal(uniform, random.Uniform(2.5, 7.0).ToString("R", CultureInfo.InvariantCulture));
        Assert.Equal(unweighted, string.Concat(Enumerable.Range(0, 3).Select(_ => random.Choices("xyz".ToCharArray()))));
        Assert.Equal((ulong)bits32, random.GetRandBits(32));
        Assert.Equal(bigInt, random.RandInt(0, 1L << 33));
    }
}
