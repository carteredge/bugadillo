using Bugadillo.Core.Markdown;

namespace Bugadillo.Core.Tests.Markdown;

public sealed class MarkdownTablesTests
{
    private const string TwoByTwo = "|     |     |\n| --- | --- |\n|     |     |";

    private static string Insert(string marked, int rows = 2, int columns = 2)
    {
        var (text, from, _) = Marked.Unmark(marked);
        var insertion = MarkdownTables.Insert(text, from, rows, columns);
        return Marked.Mark(insertion.Edit.ApplyTo(text), insertion.SelectionFrom, insertion.SelectionTo);
    }

    [Fact]
    public void Create_CountsTheHeaderAsARow() =>
        Assert.Equal(TwoByTwo, MarkdownTables.Create(2, 2));

    [Fact]
    public void Create_OneRow_IsAHeaderWithItsDelimiterRow() =>
        Assert.Equal("|     |\n| --- |", MarkdownTables.Create(1, 1));

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 0)]
    public void Create_EmptyTable_Throws(int rows, int columns) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => MarkdownTables.Create(rows, columns));

    [Fact]
    public void Insert_EmptyNote_PlacesTheCursorInTheFirstHeaderCell() =>
        Assert.Equal("| |    |     |\n| --- | --- |\n|     |     |", Insert("|"));

    [Fact]
    public void Insert_AfterALineOfText_LeavesABlankLineBetween() =>
        Assert.Equal("Text\n\n| |    |     |\n| --- | --- |\n|     |     |", Insert("Te|xt"));

    [Fact]
    public void Insert_BeforeMoreText_LeavesABlankLineAfter() =>
        Assert.Equal("Text\n\n| |    |     |\n| --- | --- |\n|     |     |\n\nMore", Insert("Te|xt\nMore"));

    [Fact]
    public void Insert_OnABlankLineBetweenParagraphs_UsesThatLine() =>
        Assert.Equal("A\n\n| |    |     |\n| --- | --- |\n|     |     |\n\nB", Insert("A\n|\nB"));

    [Fact]
    public void Insert_OnABlankLineAlreadySeparated_AddsNoExtraLines() =>
        Assert.Equal("A\n\n| |    |     |\n| --- | --- |\n|     |     |\n\nB", Insert("A\n\n|\n\nB"));
}
