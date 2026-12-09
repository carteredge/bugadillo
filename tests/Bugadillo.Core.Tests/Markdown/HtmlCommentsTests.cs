using Bugadillo.Core.Markdown;

namespace Bugadillo.Core.Tests.Markdown;

// Selections are written into the text: « and » mark a selection, and | marks a cursor.
public sealed class HtmlCommentsTests
{
    private const char SelectionStart = '«';
    private const char SelectionEnd = '»';
    private const char Cursor = '|';

    private static string Toggle(string marked)
    {
        var (text, from, to) = Unmark(marked);
        var toggle = HtmlComments.Toggle(text, from, to);
        return Mark(toggle.Edit.ApplyTo(text), toggle.SelectionFrom, toggle.SelectionTo);
    }

    private static (string Text, int From, int To) Unmark(string marked)
    {
        var cursor = marked.IndexOf(Cursor);
        if (cursor >= 0)
        {
            return (marked.Remove(cursor, 1), cursor, cursor);
        }

        var from = marked.IndexOf(SelectionStart);
        var to = marked.IndexOf(SelectionEnd) - 1;
        return (marked.Remove(from, 1).Remove(to, 1), from, to);
    }

    private static string Mark(string text, int from, int to) =>
        from == to
            ? text.Insert(from, Cursor.ToString())
            : text.Insert(to, SelectionEnd.ToString()).Insert(from, SelectionStart.ToString());

    [Theory]
    [InlineData("A «b» c", "A <!-- «b» --> c")]
    [InlineData("«A b» c", "<!-- «A b» --> c")]
    [InlineData("a\n«b\nc»", "a\n<!-- «b\nc» -->")]
    public void Toggle_Selection_WrapsExactlyTheSelectedText(string before, string after) =>
        Assert.Equal(after, Toggle(before));

    [Fact]
    public void Toggle_NoSelection_WrapsTheLineInsideItsIndentation() =>
        Assert.Equal("a\n  <!-- b|c -->  \nd", Toggle("a\n  b|c  \nd"));

    [Theory]
    [InlineData("|  text", "  <!-- |text -->")]
    [InlineData(" | text", "  <!-- |text -->")]
    [InlineData("text|", "<!-- text| -->")]
    [InlineData("text|  ", "<!-- text| -->  ")]
    public void Toggle_NoSelection_KeepsTheCursorOnTheSameText(string before, string after) =>
        Assert.Equal(after, Toggle(before));

    [Theory]
    [InlineData("a\n|\nb", "a\n<!-- | -->\nb")]
    [InlineData("|", "<!-- | -->")]
    [InlineData("a\n  |\nb", "a\n  <!-- | -->\nb")]
    public void Toggle_EmptyLine_InsertsAnEmptyCommentWithTheCursorInside(string before, string after) =>
        Assert.Equal(after, Toggle(before));

    [Theory]
    [InlineData("a\n<!-- b|c -->\nd", "a\nb|c\nd")]
    [InlineData("  <!-- b| -->", "  b|")]
    [InlineData("<!--[^1]-->|", "[^1]|")]
    [InlineData("<!-- «a b c» -->", "«a b c»")]
    [InlineData("x «<!-- b -->» y", "x «b» y")]
    [InlineData("<!---->|", "|")]
    public void Toggle_AllOfACommentsText_RemovesThatComment(string before, string after) =>
        Assert.Equal(after, Toggle(before));

    [Theory]
    [InlineData("<!-- a «b» c -->", "<!-- a --> «b» <!-- c -->")]
    [InlineData("<!-- a «b c» -->", "<!-- a --> «b c»")]
    [InlineData("<!-- «a b» c -->", "«a b» <!-- c -->")]
    [InlineData("<!-- a« b »c -->", "<!-- a -->« b »<!-- c -->")]
    [InlineData("<!--a «b» c-->", "<!--a --> «b» <!-- c-->")]
    [InlineData("<!-- a «b c -->» d", "<!-- a --> «b c» d")]
    public void Toggle_PartOfAComment_UncommentsOnlyThatPart(string before, string after) =>
        Assert.Equal(after, Toggle(before));

    [Fact]
    public void Toggle_NoSelectionOnALineInsideAMultiLineComment_UncommentsThatLine() =>
        Assert.Equal("<!-- a -->\nb|\n<!-- c -->", Toggle("<!-- a\nb|\nc -->"));

    [Fact]
    public void Toggle_EmptyLineInsideAComment_RemovesTheWholeComment() =>
        Assert.Equal("a\n|\nb", Toggle("<!-- a\n|\nb -->"));

    [Theory]
    [InlineData("<!-- a\nb|", "<!-- a -->\nb|")]
    [InlineData("<!-- a|", "a|")]
    [InlineData("<!-- «a» b", "«a» <!-- b")]
    public void Toggle_UnclosedComment_LeavesTheRestUnclosed(string before, string after) =>
        Assert.Equal(after, Toggle(before));

    [Fact]
    public void Toggle_CommentsElsewhere_AreLeftAlone() =>
        Assert.Equal("<!-- x --> <!-- «a» --> <!-- y -->", Toggle("<!-- x --> «a» <!-- y -->"));

    [Fact]
    public void Toggle_UncommentingWithSelectionOnDelimiters_SelectsTheContent() =>
        Assert.Equal("«abc»", Toggle("«<!-- abc -->»"));

    [Theory]
    [InlineData("«a <!-- b --> c»", "<!-- «a b c» -->")]
    [InlineData("<!-- a «b --> c» d", "<!-- a «b c» --> d")]
    [InlineData("«a <!-- b» c --> d", "<!-- «a b» c --> d")]
    [InlineData("a| <!-- b -->", "<!-- a| b -->")]
    [InlineData("a<!---->|", "<!-- a| -->")]
    public void Toggle_CommentsTouchingTheSection_MergeIntoOneComment(string before, string after) =>
        Assert.Equal(after, Toggle(before));

    [Fact]
    public void Toggle_SelectionEndingInsideADelimiter_EndsWhereTheDelimiterWas() =>
        Assert.Equal("<!-- «a »b -->", Toggle("«a <!-»- b -->"));

    [Theory]
    [InlineData("A «b» c", "A <!-- «b» --> c")]
    [InlineData("a\n|\nb", "a\n<!-- | -->\nb")]
    public void Comment_OutsideComments_Comments(string before, string after)
    {
        var (text, from, to) = Unmark(before);
        var comment = HtmlComments.Comment(text, from, to)!;

        Assert.Equal(after, Mark(comment.Edit.ApplyTo(text), comment.SelectionFrom, comment.SelectionTo));
    }

    [Theory]
    [InlineData("<!-- a «b» c -->")]
    [InlineData("<!-- b| -->")]
    public void Comment_AlreadyCommented_ReturnsNull(string marked)
    {
        var (text, from, to) = Unmark(marked);

        Assert.Null(HtmlComments.Comment(text, from, to));
    }

    [Fact]
    public void Uncomment_InsideAComment_Uncomments()
    {
        var (text, from, to) = Unmark("<!-- a «b» c -->");
        var uncomment = HtmlComments.Uncomment(text, from, to)!;

        Assert.Equal("<!-- a --> «b» <!-- c -->", Mark(uncomment.Edit.ApplyTo(text), uncomment.SelectionFrom, uncomment.SelectionTo));
    }

    [Theory]
    [InlineData("A «b» c")]
    [InlineData("«<!-- a --> b»")]
    [InlineData("plain|")]
    public void Uncomment_NotInsideOneComment_ReturnsNull(string marked)
    {
        var (text, from, to) = Unmark(marked);

        Assert.Null(HtmlComments.Uncomment(text, from, to));
    }

    [Fact]
    public void Toggle_ReturnsASingleEdit() =>
        Assert.Equal(new TextEdit(2, 3, "<!-- b -->"), HtmlComments.Toggle("a b c", 2, 3).Edit);

    [Fact]
    public void Find_ReturnsEachCommentAndAnUnclosedOneToTheEnd()
    {
        const string text = "a <!-- b --> c <!-- d";

        var comments = HtmlComments.Find(text);

        Assert.Equal([text.IndexOf("<!-- b"), text.IndexOf("<!-- d")], comments.Select(comment => comment.Start));
        Assert.Equal([text.IndexOf(" c"), text.Length], comments.Select(comment => comment.End));
    }

    [Theory]
    [InlineData("```\n<!-- x -->\n```")]
    [InlineData("`<!-- x -->`")]
    [InlineData("    <!-- x -->")]
    public void Find_IgnoresCommentSyntaxInCode(string text) =>
        Assert.Empty(HtmlComments.Find(text));

    [Fact]
    public void Toggle_CommentSyntaxInCode_IsCommentedLikeOtherText() =>
        Assert.Equal("<!-- `<!--`| -->", Toggle("`<!--`|"));
}
