using Bugadillo.Core.Markdown;

namespace Bugadillo.Core.Tests.Markdown;

public sealed class FootnoteScannerTests
{
    [Fact]
    public void Scan_FindsReferencesAndDefinitions()
    {
        var tokens = FootnoteScanner.Scan("Text[^1] and[^note].\n\n[^1]: First.\n[^note]: Named.");

        Assert.Equal(
            [
                new FootnoteToken("1", 6, IsDefinition: false),
                new FootnoteToken("note", 14, IsDefinition: false),
                new FootnoteToken("1", 24, IsDefinition: true),
                new FootnoteToken("note", 37, IsDefinition: true),
            ],
            tokens);
    }

    [Fact]
    public void Scan_DefinitionMayContainReferences()
    {
        var tokens = FootnoteScanner.Scan("[^1]: See also[^2].");

        Assert.Equal([true, false], tokens.Select(token => token.IsDefinition));
    }

    [Fact]
    public void Scan_DefinitionIndentedUpToThreeSpaces_IsDefinition()
    {
        Assert.True(Assert.Single(FootnoteScanner.Scan("Text\n\n   [^1]: Note.")).IsDefinition);
    }

    [Fact]
    public void Scan_ReferenceFollowedByColonMidLine_IsReference()
    {
        Assert.False(Assert.Single(FootnoteScanner.Scan("As noted[^1]: more.")).IsDefinition);
    }

    [Theory]
    [InlineData("Write `[^1]` or ``[^2]`` to add one.")]
    [InlineData("```\n[^1]\n```")]
    [InlineData("~~~~\n[^1]\n~~~~")]
    [InlineData("```\n[^1]\n~~~\nstill code [^1]\n```")]
    [InlineData("Paragraph.\n\n    [^1]: Indented code.")]
    [InlineData("A <!--[^1]--> comment.")]
    [InlineData("<!-- [^1]: Commented definition.\n    with a second line -->")]
    [InlineData("---\nnote: \"[^1]\"\n---\nBody")]
    [InlineData("```\n[^1]: Unclosed fence.")]
    [InlineData("Text\n\n```\n\n[^1]")]
    [InlineData("<div>\n[^1]\n</div>")]
    [InlineData("See <a title=\"[^1]\">this</a>.")]
    [InlineData("<note>\n[^1]: Raw HTML.\n</note>")]
    [InlineData("<div markdown>\n`[^1]`\n</div>")]
    public void Scan_IgnoresCodeCommentsHtmlBlocksAndFrontMatter(string text)
    {
        Assert.Empty(FootnoteScanner.Scan(text));
    }

    [Theory]
    [InlineData("<div markdown>\nText[^1]\n</div>")]
    [InlineData("<div markdown>Text[^1]</div>")]
    [InlineData("<div>\n\nText[^1]\n\n</div>")]
    [InlineData("<span>Text[^1]</span>")]
    public void Scan_MarkdownInsideHtml_FindsFootnotesAtTheirOriginalPositions(string text)
    {
        var token = Assert.Single(FootnoteScanner.Scan(text));

        Assert.Equal(text.IndexOf("[^1]") + 2, token.LabelStart);
    }

    [Fact]
    public void Scan_IncludingComments_FindsCommentedFootnotesButNotCode()
    {
        var tokens = FootnoteScanner.Scan("A<!--[^1]--> `[^2]`\n\n<!-- [^1]: a -->", includeComments: true);

        Assert.Equal([("1", false), ("1", true)], tokens.Select(token => (token.Label, token.IsDefinition)));
    }

    [Fact]
    public void Scan_InsideOtherInlineHtml_IsFootnote()
    {
        Assert.Single(FootnoteScanner.Scan("Some <b>bold[^1]</b> text."));
    }

    [Fact]
    public void Scan_IndentedListContinuation_IsNotCode()
    {
        var token = Assert.Single(FootnoteScanner.Scan("- Item\n\n    More about the item[^1]."));

        Assert.Equal("1", token.Label);
    }

    [Fact]
    public void Scan_HandlesWindowsLineEndings()
    {
        var tokens = FootnoteScanner.Scan("A[^1]\r\n\r\n[^1]: Note.");

        Assert.Equal([3, 11], tokens.Select(token => token.LabelStart));
        Assert.True(tokens[1].IsDefinition);
    }

    [Fact]
    public void StartAndEnd_SpanTheWholeFootnote()
    {
        var token = Assert.Single(FootnoteScanner.Scan("ab[^12]cd"));

        Assert.Equal((2, 7), (token.Start, token.End));
    }

    [Fact]
    public void Lines_SplitsOnNewlinesAndTrimsCarriageReturns()
    {
        Assert.Equal([(0, "a"), (3, "b"), (5, "")], FootnoteScanner.Lines("a\r\nb\n"));
    }
}
