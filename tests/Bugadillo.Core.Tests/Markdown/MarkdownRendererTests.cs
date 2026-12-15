using Bugadillo.Core.Markdown;

namespace Bugadillo.Core.Tests.Markdown;

public sealed class MarkdownRendererTests
{
    private readonly MarkdownRenderer renderer = new();

    [Fact]
    public void RenderHtml_HeadingsGetGitHubStyleAnchors()
    {
        var html = renderer.RenderHtml("# Aria's Ranger Notes");

        Assert.Contains("<h1 id=\"arias-ranger-notes\">Aria's Ranger Notes</h1>", html);
    }

    [Fact]
    public void RenderHtml_PointsLocalImagesAtTheImageHost_AndLeavesOthers()
    {
        var html = renderer.RenderHtml(
            "![a](pics/a.png) ![b](https://example.com/b.png) <img src=\"c.png\" alt=\"c\"> [link](d.png)",
            @"C:\notes\note.md");

        Assert.Contains("src=\"https://local-image.bugadillo/?path=C%3A%5Cnotes%5Cpics%5Ca.png\"", html);
        Assert.Contains("src=\"https://example.com/b.png\"", html);
        Assert.Contains("src=\"https://local-image.bugadillo/?path=C%3A%5Cnotes%5Cc.png\"", html);
        Assert.Contains("href=\"d.png\"", html);
    }

    [Fact]
    public void RenderHtml_KeepsRelativeImages_InAnUntitledNote()
    {
        Assert.Contains("src=\"a.png\"", renderer.RenderHtml("![a](a.png)"));
    }

    [Fact]
    public void RenderHtml_KeepsFileLinks_SoTheyCanBeFollowed()
    {
        var html = renderer.RenderHtml("[d](file:///D:/docs/d.pdf) <a href=\"javascript:alert(1)\">x</a>");

        Assert.Contains("href=\"file:///D:/docs/d.pdf\"", html);
        Assert.DoesNotContain("javascript", html);
    }

    [Fact]
    public void RenderHtml_RendersPipeTables()
    {
        var html = renderer.RenderHtml("| Item | Cost |\n|---|---|\n| Rope | 2 |");

        Assert.Contains("<table>", html);
        Assert.Contains("<td>Rope</td>", html);
    }

    [Fact]
    public void RenderHtml_OmitsFrontMatter()
    {
        var html = renderer.RenderHtml("---\ncreated: 2026-11-30\n---\nBody text");

        Assert.DoesNotContain("created", html);
        Assert.Contains("<p>Body text</p>", html);
    }

    [Fact]
    public void RenderHtml_LinksAngleBracketAddresses()
    {
        var html = renderer.RenderHtml("See <https://example.com> for more.");

        Assert.Contains("<a href=\"https://example.com\">", html);
    }

    [Fact]
    public void RenderHtml_KeepsRelativeLinksAndImages()
    {
        var html = renderer.RenderHtml("[Borin](characters/borin.md#history) ![Map](media/map.png)");

        Assert.Contains("href=\"characters/borin.md#history\"", html);
        Assert.Contains("src=\"media/map.png\"", html);
    }

    [Fact]
    public void RenderHtml_KeepsMailtoLinks()
    {
        var html = renderer.RenderHtml("[Write](mailto:someone@example.com) and <other@example.com>");

        Assert.Contains("href=\"mailto:someone@example.com\"", html);
        Assert.Contains("href=\"mailto:other@example.com\"", html);
    }

    [Theory]
    [InlineData("Go to https://example.com today")]
    [InlineData("Go to www.example.com today")]
    [InlineData("Mail me@example.com today")]
    public void RenderHtml_LeavesBareAddressesAsText(string markdown) =>
        Assert.DoesNotContain("<a ", renderer.RenderHtml(markdown));

    [Fact]
    public void RenderHtml_KeepsLayoutHtmlWithClassesAndIds()
    {
        var html = renderer.RenderHtml("<div class=\"sidebar\" id=\"stats\" style=\"width: 50%\">Stats</div>");

        Assert.Contains("class=\"sidebar\"", html);
        Assert.Contains("id=\"stats\"", html);
        Assert.Contains("width: 50%", html);
    }

    [Fact]
    public void RenderHtml_KeepsStyleBlocks()
    {
        var html = renderer.RenderHtml("<style>\nh1 { color: green; }\n</style>\n\n# Title");

        Assert.Contains("<style>h1 { color: rgba(0, 128, 0, 1) }</style>", html);
    }

    [Theory]
    [InlineData("<script>alert('x')</script>", "<script")]
    [InlineData("<img src=\"a.png\" onerror=\"alert('x')\">", "onerror")]
    [InlineData("[Click](javascript:alert('x'))", "javascript:")]
    [InlineData("<iframe src=\"https://example.com\"></iframe>", "<iframe")]
    [InlineData("<a href=\"https://example.com\" onclick=\"alert('x')\">x</a>", "onclick")]
    public void RenderHtml_RemovesActiveContent(string markdown, string forbidden)
    {
        var html = renderer.RenderHtml(markdown);

        Assert.DoesNotContain(forbidden, html, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("==marked==", "<mark>marked</mark>")]
    [InlineData("H~2~O", "H<sub>2</sub>O")]
    [InlineData("x^2^", "x<sup>2</sup>")]
    [InlineData("~~gone~~", "<del>gone</del>")]
    public void RenderHtml_RendersExtraEmphasis(string markdown, string expected)
    {
        Assert.Contains(expected, renderer.RenderHtml(markdown));
    }

    [Fact]
    public void RenderHtml_DoesNotRenderInsertedText()
    {
        Assert.DoesNotContain("<ins>", renderer.RenderHtml("++added++"));
    }

    [Fact]
    public void RenderHtml_RendersFootnotes()
    {
        var html = renderer.RenderHtml("A claim[^1].\n\n[^1]: The source.");

        Assert.Contains("href=\"#fn:1\"", html);
        Assert.Contains("class=\"footnote-ref\"", html);
        Assert.Contains("<div class=\"footnotes\">", html);
        Assert.Contains("The source.", html);
    }

    private static int CountOf(string html, string fragment) =>
        (html.Length - html.Replace(fragment, string.Empty, StringComparison.Ordinal).Length) / fragment.Length;

    [Fact]
    public void RenderHtml_ReusedFootnoteLabel_PairsReferencesWithDefinitionsInOrder()
    {
        var html = renderer.RenderHtml("A[^1] B[^1]\n\n[^1]: first\n[^1]: second");

        Assert.Equal(2, CountOf(html, "<li id=\"fn:"));
        Assert.Contains("href=\"#fn:1\"", html);
        Assert.Contains("href=\"#fn:2\"", html);
        Assert.Contains("second", html);
        Assert.Equal(1, CountOf(html, "href=\"#fnref:2\""));
    }

    [Fact]
    public void RenderHtml_ExtraReferences_AllLinkToLastDefinition()
    {
        var html = renderer.RenderHtml("A[^1] B[^1] C[^1]\n\n[^1]: only");

        Assert.Equal(3, CountOf(html, "href=\"#fn:1\""));
        Assert.Equal(3, CountOf(html, "footnote-back-ref"));
    }

    [Fact]
    public void RenderHtml_ExtraDefinitions_LinkBackToLastReference()
    {
        var html = renderer.RenderHtml("A[^1] B.\n\n[^1]: first\n[^1]: second\n[^1]: third");

        Assert.Equal(3, CountOf(html, "<li id=\"fn:"));
        Assert.Equal(1, CountOf(html, "class=\"footnote-ref\""));
        Assert.Equal(3, CountOf(html, "href=\"#fnref:1\""));
        Assert.DoesNotContain("\u200B", html, StringComparison.Ordinal);
    }

    [Fact]
    public void RenderHtml_ReusedLabel_InternalLabelsAvoidExistingLabels()
    {
        var html = renderer.RenderHtml("A[^1] B[^1] C[^1-2]\n\n[^1]: a\n[^1]: b\n[^1-2]: c");

        Assert.Equal(3, CountOf(html, "<li id=\"fn:"));
        Assert.Equal(3, CountOf(html, "class=\"footnote-ref\""));
    }

    [Fact]
    public void RenderHtml_ExtraDefinitionAfterList_LeavesNoMarker()
    {
        var html = renderer.RenderHtml("A[^1]\n\n[^1]: first\n- item\n[^1]: lazy continuation");

        Assert.DoesNotContain("[^1-2]", html, StringComparison.Ordinal);
        Assert.DoesNotContain("\u200B", html, StringComparison.Ordinal);
    }

    [Fact]
    public void RenderHtml_ReusedLabelInRawHtmlBlock_LeavesNoMarker()
    {
        var html = renderer.RenderHtml("<div>\n[^1]\n</div>\n\n[^1]: one\n\n[^1]: two\n");

        Assert.DoesNotContain("[^1-2]", html, StringComparison.Ordinal);
        Assert.DoesNotContain("\u200B", html, StringComparison.Ordinal);
    }

    [Fact]
    public void RenderHtml_MarkdownAttribute_RendersTheContentAsMarkdown()
    {
        var html = renderer.RenderHtml("<div class=\"aside\" markdown>\n*Note*[^1]\n</div>\n\n[^1]: one");

        Assert.Contains("<div class=\"aside\">", html);
        Assert.Contains("<em>Note</em>", html);
        Assert.Contains("class=\"footnote-ref\"", html);
        Assert.DoesNotContain("markdown", html, StringComparison.Ordinal);
    }

    [Fact]
    public void RenderHtml_HtmlBlockWithoutMarkdownAttribute_KeepsItsContentRaw()
    {
        var html = renderer.RenderHtml("<div>\n*Note*\n</div>");

        Assert.Contains("*Note*", html);
        Assert.DoesNotContain("<em>", html);
    }

    [Fact]
    public void RenderHtml_ReusedLabelInCode_IsNotPaired()
    {
        var html = renderer.RenderHtml("A[^1] `[^1]`\n\n[^1]: note");

        Assert.Contains("<code>[^1]</code>", html);
        Assert.Equal(1, CountOf(html, "class=\"footnote-ref\""));
    }

    [Fact]
    public void RenderHtml_RendersTaskListCheckboxes()
    {
        var html = renderer.RenderHtml("- [x] Done\n- [ ] Not done");

        Assert.Contains("class=\"task-list-item\"", html);
        Assert.Contains("type=\"checkbox\"", html);
        Assert.Contains("checked", html);
    }

    [Theory]
    [InlineData("Before\n\n\\\\\\\n\nAfter")]
    [InlineData("Before\n\\\\\\\nAfter")]
    public void RenderHtml_RendersPageBreak(string markdown)
    {
        var html = renderer.RenderHtml(markdown);

        Assert.Contains("<div class=\"page-break\"></div>", html);
        Assert.Contains("<p>Before</p>", html);
        Assert.Contains("<p>After</p>", html);
    }

    [Theory]
    [InlineData(" \\\\\\")]
    [InlineData("\\\\\\ ")]
    [InlineData("text \\\\\\")]
    [InlineData("\\\\\\\\")]
    public void RenderHtml_PageBreakMarkerWithOtherContent_RendersLiterally(string markdown)
    {
        Assert.DoesNotContain("page-break", renderer.RenderHtml(markdown));
    }

    [Fact]
    public void RenderHtml_PageBreakMarkerInCodeBlock_StaysCode()
    {
        var html = renderer.RenderHtml("```\n\\\\\\\n```");

        Assert.DoesNotContain("page-break", html);
        Assert.Contains("<code>", html);
    }

    [Fact]
    public void RenderHtml_EmptyText_ReturnsEmptyHtml()
    {
        Assert.Equal(string.Empty, renderer.RenderHtml(string.Empty));
    }
}
