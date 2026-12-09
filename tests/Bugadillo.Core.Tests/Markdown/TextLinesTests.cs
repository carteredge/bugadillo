using Bugadillo.Core.Markdown;

namespace Bugadillo.Core.Tests.Markdown;

public sealed class TextLinesTests
{
    [Theory]
    [InlineData("one\ntwo\nthree", 5, 4, 7)]
    [InlineData("one\ntwo", 0, 0, 3)]
    [InlineData("one\ntwo", 3, 0, 3)]
    [InlineData("one\n", 4, 4, 4)]
    [InlineData("", 0, 0, 0)]
    public void LineAt_ReturnsTheLineWithoutItsBreak(string text, int position, int start, int end) =>
        Assert.Equal(new TextRange(start, end), TextLines.LineAt(text, position));

    [Theory]
    [InlineData("a\n  b c  \nd", 4, 4, 7)]
    [InlineData("a\n   \nd", 3, 3, 3)]
    public void LineContentAt_TrimsIndentationAndTrailingSpaces(string text, int position, int start, int end) =>
        Assert.Equal(new TextRange(start, end), TextLines.LineContentAt(text, position));

    [Fact]
    public void SelectionOrLineContent_UsesTheSelectionWhenThereIsOne() =>
        Assert.Equal(new TextRange(1, 2), TextLines.SelectionOrLineContent("abc", 1, 2));

    [Fact]
    public void SelectionOrLineContent_UsesTheLineWithoutASelection() =>
        Assert.Equal(new TextRange(0, 3), TextLines.SelectionOrLineContent("abc", 1, 1));

    [Fact]
    public void LinesTouching_ReturnsEveryTouchedLine() =>
        Assert.Equal([new TextRange(0, 3), new TextRange(4, 7), new TextRange(8, 13)], TextLines.LinesTouching("one\ntwo\nthree", new TextRange(1, 9)));

    [Fact]
    public void LinesTouching_SelectionEndingAtALineStart_LeavesThatLineOut() =>
        Assert.Equal([new TextRange(0, 3)], TextLines.LinesTouching("one\ntwo", new TextRange(0, 4)));

    [Fact]
    public void LinesTouching_EmptyRange_IsItsLine() =>
        Assert.Equal([new TextRange(4, 7)], TextLines.LinesTouching("one\ntwo", new TextRange(5, 5)));

    [Fact]
    public void LinesTouching_CursorOnTheEmptyLastLine_IsThatLine() =>
        Assert.Equal([new TextRange(4, 4)], TextLines.LinesTouching("one\n", new TextRange(4, 4)));
}
