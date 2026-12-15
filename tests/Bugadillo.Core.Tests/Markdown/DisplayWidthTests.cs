using Bugadillo.Core.Markdown;

namespace Bugadillo.Core.Tests.Markdown;

public sealed class DisplayWidthTests
{
    [Theory]
    [InlineData("", 0)]
    [InlineData("abc", 3)]
    [InlineData("名前", 4)]
    [InlineData("한글", 4)]
    [InlineData("ｱ", 1)]
    [InlineData("ＡＢ", 4)]
    [InlineData("😀", 2)]
    [InlineData("👍🏽", 2)]
    [InlineData("❤️", 2)]
    [InlineData("é", 1)]
    [InlineData("a名b", 4)]
    public void CountsColumnsAsAMonospacedFontShowsThem(string text, int width) =>
        Assert.Equal(width, DisplayWidth.Of(text));
}
