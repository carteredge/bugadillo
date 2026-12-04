using Bugadillo.Core.Markdown;

namespace Bugadillo.Core.Tests.Markdown;

public sealed class MarkdownInHtmlTests
{
    private static ExpandedMarkdown Expand(string text) => LiteralRegions.ExpandMarkdownInHtml(text);

    [Theory]
    [InlineData("<div markdown>\n*a*\n</div>", "<div>\n\n\n*a*\n\n\n</div>")]
    [InlineData("<div markdown>*a*</div>", "<div>\n\n*a*\n\n</div>")]
    [InlineData("<div class=\"x\" markdown>\n*a*\n</div>", "<div class=\"x\">\n\n\n*a*\n\n\n</div>")]
    [InlineData("<div markdown=\"1\" class=\"x\">\n*a*\n</div>", "<div class=\"x\">\n\n\n*a*\n\n\n</div>")]
    [InlineData("<DIV MARKDOWN>\n*a*\n</DIV>", "<DIV>\n\n\n*a*\n\n\n</DIV>")]
    [InlineData("<note markdown>\n*a*\n</note>", "<note>\n\n\n*a*\n\n\n</note>")]
    public void Expand_MarkdownAttribute_PutsTheTagsOnTheirOwnLines(string text, string expected) =>
        Assert.Equal(expected, Expand(text).Text);

    [Fact]
    public void Expand_ClosingTagInALaterBlock_IsLeftWhereItIs() =>
        Assert.Equal("<div>\n\n\na\n\nb\n</div>", Expand("<div markdown>\na\n\nb\n</div>").Text);

    [Theory]
    [InlineData("<div>\n*a*\n</div>")]
    [InlineData("<div data-markdown>\n*a*\n</div>")]
    [InlineData("<pre markdown>\n*a*\n</pre>")]
    [InlineData("<!-- markdown -->")]
    [InlineData("> <div markdown>\n> *a*\n> </div>")]
    [InlineData("Text <span markdown>*a*</span>")]
    public void Expand_NoMarkdownBlock_LeavesTheTextUnchanged(string text)
    {
        var expanded = Expand(text);

        Assert.True(expanded.IsUnchanged);
        Assert.Equal(text, expanded.Text);
    }

    [Fact]
    public void ToOriginal_MapsExpandedPositionsBack()
    {
        const string text = "<div markdown>*a*</div> ";
        var expanded = Expand(text);

        Assert.Equal(text.IndexOf("*a*"), expanded.ToOriginal(expanded.Text.IndexOf("*a*")));
        Assert.Equal(text.IndexOf("</div>"), expanded.ToOriginal(expanded.Text.IndexOf("</div>")));
        Assert.Equal(text.Length, expanded.ToOriginal(expanded.Text.Length));
        Assert.Equal(0, expanded.ToOriginal(0));
    }

    [Fact]
    public void ToOriginal_PositionInsideInsertedText_MapsToTheInsertionPoint()
    {
        const string text = "<div markdown>a</div>";
        var expanded = Expand(text);
        var insertionPoint = text.IndexOf('>') + 1;

        Assert.Equal(insertionPoint, expanded.ToOriginal(expanded.Text.IndexOf('>') + 2));
    }
}
