using Bugadillo.Core.Markdown;

namespace Bugadillo.Core.Tests.Markdown;

public sealed class NaturalComparerTests
{
    private static int Sign(string x, string y) => Math.Sign(NaturalComparer.Instance.Compare(x, y));

    [Theory]
    [InlineData("item 2", "item 10")]
    [InlineData("apple", "Banana")]
    [InlineData("a", "ab")]
    [InlineData("item 007", "item 8")]
    [InlineData("x9", "xa")]
    public void Compare_FirstSortsBeforeSecond(string first, string second)
    {
        Assert.Equal(-1, Sign(first, second));
        Assert.Equal(1, Sign(second, first));
    }

    [Theory]
    [InlineData("Apple", "apple")]
    [InlineData("item 2", "item 02")]
    [InlineData("", "")]
    public void Compare_EquivalentText_IsEqual(string first, string second) =>
        Assert.Equal(0, Sign(first, second));

    [Fact]
    public void Compare_HandlesNull()
    {
        Assert.Equal(0, Sign(null!, null!));
        Assert.Equal(-1, Sign(null!, "a"));
        Assert.Equal(1, Sign("a", null!));
    }

    [Fact]
    public void Compare_NumbersLongerThanAnyIntegerType_StillCompareByValue() =>
        Assert.Equal(-1, Sign("99999999999999999999999", "100000000000000000000000"));
}
