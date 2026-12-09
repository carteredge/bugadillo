using Bugadillo.Core.Markdown;

namespace Bugadillo.Core.Tests.Markdown;

// Selections are written into the text: « and » mark a selection, and | marks a cursor.
public sealed class BlockquotesTests
{
    private static string Add(string marked)
    {
        var (text, from, to) = Marked.Unmark(marked);
        var quote = Blockquotes.Add(text, from, to);
        return Marked.Mark(quote.Edit.ApplyTo(text), quote.SelectionFrom, quote.SelectionTo);
    }

    [Theory]
    [InlineData("a\nb|c\nd", "a\n> b|c\nd")]
    [InlineData("|", "> |")]
    [InlineData("«a\nb»", "> «a\n> b»")]
    [InlineData("a«b\nc»d\ne", "> a«b\n> c»d\ne")]
    public void Add_QuotesEveryTouchedLine(string before, string after) =>
        Assert.Equal(after, Add(before));

    [Fact]
    public void Add_SelectionEndingAtALineStart_LeavesThatLineAlone() =>
        Assert.Equal("> «a\n»b", Add("«a\n»b"));

    [Fact]
    public void Add_BlankLinesAmongSeveral_GetAMarkerWithoutASpace() =>
        Assert.Equal("> «a\n>\n> b»", Add("«a\n\nb»"));

    [Fact]
    public void Add_QuotedLines_GainAnotherLevel() =>
        Assert.Equal("> > a|", Add("> a|"));
}
