using Bugadillo.Core.Markdown;

namespace Bugadillo.Core.Tests.Markdown;

public sealed class SortKeysTests
{
    [Theory]
    [InlineData("> - [ ] **Bold** [link](x.md) `code` <b>tag</b>[^1]", "Bold link code tag")]
    [InlineData("1. ==marked== ~~struck~~", "marked struck")]
    [InlineData("## Heading", "Heading")]
    [InlineData("![alt text](image.png)", "alt text")]
    [InlineData("a &amp; b", "a & b")]
    [InlineData("1.", "")]
    [InlineData("---", "")]
    public void Text_IsWhatThePreviewShows(string line, string expected) =>
        Assert.Equal(expected, SortKeys.Text(line));

    [Theory]
    [InlineData("| a | **b** |", "a\tb")]
    [InlineData("a | b", "a\tb")]
    [InlineData(@"| a \| b |", "a | b")]
    [InlineData("x", "x")]
    public void TableRow_ComparesCellByCell(string row, string expected) =>
        Assert.Equal(expected, SortKeys.TableRow(row));

    [Fact]
    public void Code_ComparesAsWritten() =>
        Assert.Equal("**x**", SortKeys.Code("  **x** "));
}
