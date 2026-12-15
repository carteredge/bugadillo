using Bugadillo.Core.Markdown;

namespace Bugadillo.Core.Tests.Markdown;

public sealed class ClearFormattingTests
{
    private static string Clear(string marked, FootnoteClearing footnotes = FootnoteClearing.Keep, TableCellSeparator separator = TableCellSeparator.Space)
    {
        var (text, from, to) = Marked.Unmark(marked);
        var cleared = ClearFormatting.Clear(text, from, to, footnotes, separator);
        return cleared is null ? marked : Marked.Mark(cleared.Edit.ApplyTo(text), cleared.SelectionFrom, cleared.SelectionTo);
    }

    private static string ClearText(string marked, FootnoteClearing footnotes = FootnoteClearing.Keep, TableCellSeparator separator = TableCellSeparator.Space)
    {
        var (text, from, to) = Marked.Unmark(marked);
        var cleared = ClearFormatting.Clear(text, from, to, footnotes, separator);
        return cleared is null ? text : cleared.Edit.ApplyTo(text);
    }

    [Theory]
    [InlineData("«**bold**»", "«bold»")]
    [InlineData("«*em* and _em_»", "«em and em»")]
    [InlineData("«~~gone~~ ==marked== H~2~O x^2^»", "«gone marked H2O x2»")]
    [InlineData("«`code`»", "«code»")]
    [InlineData("«**bold *and em***»", "«bold and em»")]
    public void Clear_RemovesInlineFormattingInTheSelection(string before, string after) =>
        Assert.Equal(after, Clear(before));

    [Theory]
    [InlineData("«[text](https://example.com)»", "«text»")]
    [InlineData("«[text][ref]»\n\n[ref]: https://example.com", "«text»\n\n[ref]: https://example.com")]
    [InlineData("«![a cat](cat.png)»", "«a cat»")]
    [InlineData("«<https://example.com>»", "«https://example.com»")]
    [InlineData("«<span>tag</span>»", "«tag»")]
    public void Clear_LinksImagesAndTagsBecomeTheirText(string before, string after) =>
        Assert.Equal(after, Clear(before));

    [Theory]
    [InlineData("**ab «cd** ef»", "**ab** «cd ef»")]
    [InlineData("«ab **cd» ef**", "«ab cd» **ef**")]
    [InlineData("**ab «cd» ef**", "**ab** «cd» **ef**")]
    [InlineData("**«ab» cd**", "«ab» **cd**")]
    [InlineData("**ab «cd»**", "**ab** «cd»")]
    [InlineData("**a *«b»* c**", "**a** «b» **c**")]
    [InlineData("[ab«cd»](u)", "[ab](u)«cd»")]
    [InlineData("`ab «cd» ef`", "`ab` «cd» `ef`")]
    public void Clear_PartlySelectedFormatting_ClosesJustOutsideTheSelection(string before, string after) =>
        Assert.Equal(after, Clear(before));

    [Fact]
    public void Clear_FormattingOutsideTheSelection_IsKept() =>
        Assert.Equal("**a** «b» *c*", Clear("**a** «b» *c*"));

    [Fact]
    public void Clear_ImagePartlySelected_IsReplacedWhole() =>
        Assert.Equal("x a cat", ClearText("«x ![a» cat](cat.png)"));

    [Theory]
    [InlineData("# Title|", "Title|")]
    [InlineData("## Title ##|", "Title|")]
    [InlineData("«Title\n=====»\nText", "«Title»\nText")]
    [InlineData("«> quoted\n> more»", "«quoted\nmore»")]
    [InlineData("«> > nested»", "«nested»")]
    public void Clear_HeadingsAndQuotes_BecomePlainLines(string before, string after) =>
        Assert.Equal(after, Clear(before));

    [Theory]
    [InlineData("«- one\n- two»", "one\ntwo")]
    [InlineData("«1. one\n2. two»", "one\ntwo")]
    [InlineData("«- [ ] task\n- [x] done»", "task\ndone")]
    [InlineData("«- one\n  - nested\n    continued»", "one\nnested\ncontinued")]
    [InlineData("«> - quoted item»", "quoted item")]
    public void Clear_Lists_LoseMarkersAndIndentation(string before, string after) =>
        Assert.Equal(after, ClearText(before));

    [Fact]
    public void Clear_LineLevelFormatting_AppliesToEveryTouchedLine() =>
        Assert.Equal("Title\nText", ClearText("# Ti«tle\nTe»xt"));

    [Theory]
    [InlineData("«a\n\n---\n\nb»", "a\n\n\nb")]
    [InlineData("«a\n\n\\\\\\\n\nb»", "a\n\n\nb")]
    public void Clear_BreakLines_AreRemoved(string before, string after) =>
        Assert.Equal(after, ClearText(before));

    [Fact]
    public void Clear_FencedCode_LosesItsFencesWhenTouched() =>
        Assert.Equal("Text\nlet x = 1;\n  indented\nMore", ClearText("Text\n```js\nlet «x» = 1;\n  indented\n```\nMore"));

    [Fact]
    public void Clear_FencedCodeInAQuote_LosesTheFencesAndTheTouchedLinesQuoteMarkers() =>
        Assert.Equal("code\n>   kept", ClearText("> ```\n> «code»\n>   kept\n> ```"));

    [Fact]
    public void Clear_IndentedCodeInAQuote_IsDedented() =>
        Assert.Equal("> Para\n>\ncode", ClearText("> Para\n>\n>     «code»"));

    [Fact]
    public void Clear_BreakOnTheLastLine_TakesTheLineBreakBeforeIt() =>
        Assert.Equal("a\n", ClearText("«a\n\n---»"));

    [Fact]
    public void Clear_ImageAltTextOverSeveralLines_JoinsIt() =>
        Assert.Equal("a cat", ClearText("«![a\ncat](cat.png)»"));

    [Fact]
    public void Clear_IndentedCode_IsDedented() =>
        Assert.Equal("Para\n\ncode line", ClearText("Para\n\n«    code line»"));

    private const string Table = "| *A* | B |\n|---|---|\n| 1 | **2** |";

    // Tables contain "|", which the selection markers use for a cursor, so these tests give positions directly.
    private static string ClearAt(string text, int from, int to, FootnoteClearing footnotes = FootnoteClearing.Keep, TableCellSeparator separator = TableCellSeparator.Space) =>
        ClearFormatting.Clear(text, from, to, footnotes, separator)!.Edit.ApplyTo(text);

    [Fact]
    public void Clear_Tables_BecomeOneLinePerRowWithTheirCellFormattingCleared() =>
        Assert.Equal("A B\n1 2", ClearAt(Table, Table.IndexOf('1'), Table.IndexOf('1') + 1));

    [Fact]
    public void Clear_Tables_CanUseTabs() =>
        Assert.Equal("A\tB\n1\t2", ClearAt(Table, Table.IndexOf('1'), Table.IndexOf('1') + 1, separator: TableCellSeparator.Tab));

    [Fact]
    public void Clear_Tables_CanAlignColumnsWithSpaces()
    {
        const string text = "| Item | Cost | Note |\n|---|--:|:-:|\n| **Sword** | 15 | sharp |\n| Rope | 2 | x |";

        Assert.Equal(
            "Item   Cost  Note\nSword    15  sharp\nRope      2    x",
            ClearAt(text, 2, 3, separator: TableCellSeparator.AlignedSpaces));
    }

    [Fact]
    public void Clear_AlignedTables_CountWideCharactersAsTwoColumns()
    {
        const string text = "| 名前 | B |\n|---|---|\n| ab | c |";

        Assert.Equal("名前  B\nab    c", ClearAt(text, 2, 3, separator: TableCellSeparator.AlignedSpaces));
    }

    [Fact]
    public void Clear_AlignedTables_PadShortRows()
    {
        const string text = "| A | B | C |\n|---|---|---|\n| 1 |";

        Assert.Equal("A  B  C\n1", ClearAt(text, 2, 3, separator: TableCellSeparator.AlignedSpaces));
    }

    [Fact]
    public void Clear_Tables_ClearEveryKindOfCellFormatting()
    {
        const string text = "| `code` | <span>x</span> | <https://e.com> | a<!-- c --> |\n|---|---|---|---|";

        Assert.Equal("code x https://e.com a<!-- c -->", ClearAt(text, 2, 3));
    }

    [Fact]
    public void Clear_Tables_AreClearedWholeWhenTouched() =>
        Assert.Equal("Text\n\nA B\n1 2", ClearAt("Text\n\n" + Table, 2, 9));
    [Fact]
    public void Clear_HtmlBlocks_LoseTheirTags() =>
        Assert.Equal("\ntext\n", ClearText("«<div>\ntext\n</div>»"));

    [Theory]
    [InlineData("«a <!-- *note* --> **b**»", "a <!-- *note* --> b")]
    [InlineData("«<!-- **kept** -->\n**gone**»", "<!-- **kept** -->\ngone")]
    [InlineData("---\ntitle: \"**x**\"\n---\n«**y**»", "---\ntitle: \"**x**\"\n---\ny")]
    [InlineData("«[ref]: https://example.com»", "[ref]: https://example.com")]
    [InlineData("«a \\*not em\\* &amp; b»", "a \\*not em\\* &amp; b")]
    public void Clear_KeepsCommentsFrontMatterDefinitionsEscapesAndEntities(string before, string after) =>
        Assert.Equal(after, ClearText(before));

    [Theory]
    [InlineData("«line  \nnext»", "line\nnext")]
    [InlineData("«line\\\nnext»", "line\nnext")]
    public void Clear_HardLineBreaks_BecomeSoft(string before, string after) =>
        Assert.Equal(after, ClearText(before));

    [Fact]
    public void Clear_NoSelection_ClearsTheCurrentLine() =>
        Assert.Equal("**a**\nb|\n**c**", Clear("**a**\n**b**|\n**c**"));

    [Theory]
    [InlineData("plain «text»")]
    [InlineData("a\n|\nb")]
    public void Clear_NothingFormatted_ReturnsNull(string marked)
    {
        var (text, from, to) = Marked.Unmark(marked);

        Assert.Null(ClearFormatting.Clear(text, from, to, FootnoteClearing.Keep, TableCellSeparator.Space));
    }

    private const string FootnoteNote = "«Word[^1] and **more**»\n\n[^1]: The note\n    continues.";

    [Fact]
    public void Clear_KeepFootnotes_LeavesReferencesAndDefinitions() =>
        Assert.Equal("Word[^1] and more\n\n[^1]: The note\n    continues.", ClearText(FootnoteNote));

    [Fact]
    public void Clear_RemoveReferences_DeletesReferencesInTheSelection() =>
        Assert.Equal("Word and more\n\n[^1]: The note\n    continues.", ClearText(FootnoteNote, FootnoteClearing.RemoveReferences));

    [Fact]
    public void Clear_InlineFootnoteText_WithAnEmptyDefinition_RemovesTheReference() =>
        Assert.Equal("Word and\n\n[^1]:", ClearText("«Word[^1] and»\n\n[^1]:", FootnoteClearing.InlineText));

    [Fact]
    public void Clear_InlineFootnoteText_AfterASpace_DoesNotAddAnother() =>
        Assert.Equal("Word (n)\n\n[^1]: n", ClearText("«Word [^1]»\n\n[^1]: n", FootnoteClearing.InlineText));

    [Fact]
    public void Clear_InlineFootnoteText_ReplacesReferencesWithTheirText() =>
        Assert.Equal("Word (The note continues.) and more\n\n[^1]: The note\n    continues.", ClearText(FootnoteNote, FootnoteClearing.InlineText));

    [Theory]
    [InlineData(FootnoteClearing.Keep, "A B\n1[^1] 2")]
    [InlineData(FootnoteClearing.RemoveReferences, "A B\n1 2")]
    [InlineData(FootnoteClearing.InlineText, "A B\n1 (n) 2")]
    public void Clear_FootnotesInTables_FollowTheChoice(FootnoteClearing footnotes, string expectedTable)
    {
        const string text = "| A | B |\n|---|---|\n| 1[^1] | 2 |\n\n[^1]: n";

        Assert.StartsWith(expectedTable, ClearAt(text, text.IndexOf('1'), text.IndexOf('1') + 1, footnotes));
    }
    [Theory]
    [InlineData("«Word[^1]»\n\n[^1]: n", true)]
    [InlineData("Word[^1] «and»\n\n[^1]: n", false)]
    [InlineData("Word[^1]\n\n«[^1]: n»", false)]
    [InlineData("|Word[^1]\n\n[^1]: n", true)]
    public void HasFootnoteReferences_FindsReferencesInTheSection(string marked, bool expected)
    {
        var (text, from, to) = Marked.Unmark(marked);

        Assert.Equal(expected, ClearFormatting.HasFootnoteReferences(text, from, to));
    }
}
