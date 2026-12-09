using Bugadillo.Core.Markdown;

namespace Bugadillo.Core.Tests.Markdown;

public sealed class LineSorterTests
{
    private const string ThreeLevels = "- b\n  - b2\n    - b2y\n    - b2x\n  - b1\n- a";

    private static SortOptions Options(
        bool descending = false,
        int? levels = null,
        BlockArrangement arrangement = BlockArrangement.ByFirstLine,
        SortContents contents = SortContents.All) => new(descending, levels, arrangement, contents);

    private static string? SortText(
        string text,
        bool descending = false,
        int? levels = null,
        BlockArrangement arrangement = BlockArrangement.ByFirstLine,
        SortContents contents = SortContents.All) =>
        LineSorter.Sort(text, 0, 0, Options(descending, levels, arrangement, contents))?.Edit.ApplyTo(text);

    private static string Sort(string marked)
    {
        var (text, from, to) = Marked.Unmark(marked);
        var sort = LineSorter.Sort(text, from, to, Options())!;
        return Marked.Mark(sort.Edit.ApplyTo(text), sort.SelectionFrom, sort.SelectionTo);
    }

    private static string? SortList(string marked, bool descending = false, int? levels = null)
    {
        var (text, from, to) = Marked.Unmark(marked);
        return LineSorter.Sort(text, from, to, Options(descending, levels), SortScope.List)?.Edit.ApplyTo(text);
    }

    private static SortPlan Plan(string text) => LineSorter.Plan(text, 0, 0, SortScope.Note)!;

    // Paragraphs

    [Fact]
    public void Sort_Paragraphs_AreArrangedByTheirFirstLine() =>
        Assert.Equal("apple\n\nbanana\n\ncherry", SortText("cherry\n\napple\n\nbanana"));

    [Fact]
    public void Sort_AParagraphWrittenOnSeveralLines_StaysWhole() =>
        Assert.Null(SortText("cherry\napple\nbanana"));

    [Fact]
    public void Sort_HardLineBreaks_SplitAParagraphIntoItems_AndStayInTheirPlaces() =>
        Assert.Equal("apple  \nbanana\\\ncherry<br>\ndate", SortText("cherry  \napple\\\nbanana<br>\ndate"));

    [Fact]
    public void Sort_LinesWithoutAHardBreak_MoveWithTheirItem() =>
        Assert.Equal("alpha\nbeta  \nzed", SortText("zed  \nalpha\nbeta"));

    [Fact]
    public void Sort_Descending_ReversesTheOrder() =>
        Assert.Equal("c\n\nb\n\na", SortText("a\n\nc\n\nb", descending: true));

    [Fact]
    public void Sort_ComparesNaturallyIgnoringCase() =>
        Assert.Equal("item 2\n\nItem 10\n\nitem 11", SortText("item 11\n\nitem 2\n\nItem 10"));

    [Fact]
    public void Sort_ComparesTheShownText_NotTheMarkdown() =>
        Assert.Equal(
            "**apple**\n\n![banana](b.png)\n\n<span>mango</span>\n\nnut[^1]\n\n[Zebra](a.md)",
            SortText("[Zebra](a.md)\n\nnut[^1]\n\n**apple**\n\n<span>mango</span>\n\n![banana](b.png)"));

    [Fact]
    public void Sort_EqualKeys_KeepTheirOrder() =>
        Assert.Equal("Apple 1\n\napple 1\n\nb", SortText("b\n\nApple 1\n\napple 1"));

    [Fact]
    public void Sort_LeadingAndTrailingBlankLinesStay() =>
        Assert.Equal("\n\na\n\nb\n", SortText("\n\nb\n\na\n"));

    [Fact]
    public void Sort_KeepsFrontMatterAtTheTop() =>
        Assert.Equal("---\ntitle: x\n---\na\n\nb", SortText("---\ntitle: x\n---\nb\n\na"));

    [Theory]
    [InlineData("only one line")]
    [InlineData("\n\n")]
    [InlineData("a\n\nb")]
    public void Sort_NothingToChange_ReturnsNull(string text) =>
        Assert.Null(LineSorter.Sort(text, 0, 0, Options()));

    // Lists

    [Fact]
    public void Sort_IgnoresListMarkersWhenComparing() =>
        Assert.Equal("- **apple**\n- banana\n- [ ] cherry", SortText("- [ ] cherry\n- banana\n- **apple**"));

    [Fact]
    public void Sort_SortsEveryNestedLevelByDefault() =>
        Assert.Equal("- a\n- b\n  - b1\n  - b2\n    - b2x\n    - b2y", SortText(ThreeLevels));

    [Fact]
    public void Sort_Descending_SortsNestedLevelsDescending() =>
        Assert.Equal("- b\n  - b2\n    - b2y\n    - b2x\n  - b1\n- a", SortText("- a\n- b\n  - b1\n  - b2\n    - b2x\n    - b2y", descending: true));

    [Fact]
    public void Sort_OneLevel_LeavesChildrenInTheirOrder() =>
        Assert.Equal("- a\n- b\n  - b2\n    - b2y\n    - b2x\n  - b1", SortText(ThreeLevels, levels: 1));

    [Fact]
    public void Sort_TwoLevels_LeavesGrandchildrenInTheirOrder() =>
        Assert.Equal("- a\n- b\n  - b1\n  - b2\n    - b2y\n    - b2x", SortText(ThreeLevels, levels: 2));

    [Fact]
    public void Sort_ListItemsKeepTheirChildrenAndBlankLinesInside() =>
        Assert.Equal("- a\n  - a1\n\n    a1 text\n- b\n  - b1", SortText("- b\n  - b1\n- a\n  - a1\n\n    a1 text"));

    [Fact]
    public void Sort_WrappedTextInsideAnItem_IsNotReordered() =>
        Assert.Equal("- a\n- b\n  zeta\n  alpha", SortText("- b\n  zeta\n  alpha\n- a"));

    [Fact]
    public void Sort_LazyContinuationLines_MoveWithTheirItem()
    {
        Assert.Equal("- a\n- b\nlazy b", SortText("- b\nlazy b\n- a"));
        Assert.Equal("- x\n  - b\n  - c\n  more c\n  - d", SortText("- x\n  - d\n  - c\n  more c\n  - b"));
    }

    [Fact]
    public void Sort_AParagraphInsideAnItem_SplitsTheNestedListIntoSeparateRuns() =>
        Assert.Equal("- x\n  - c\n  - d\n\n  note\n\n  - a\n  - b", SortText("- x\n  - d\n  - c\n\n  note\n\n  - b\n  - a"));

    [Fact]
    public void Sort_NumberedItemsKeepTheNumbersInOrder() =>
        Assert.Equal("1. apple\n2. banana\n10. cherry", SortText("1. cherry\n2. apple\n10. banana"));

    [Fact]
    public void Sort_NestedNumberedItemsKeepTheNumbersInOrder() =>
        Assert.Equal("- x\n  1. a\n  2. b", SortText("- x\n  1. b\n  2. a"));

    // Several blocks

    private const string PlainThenList = "plain\n\n- b\n  - b2\n  - b1\n- a\n";

    [Fact]
    public void Sort_InPlace_SortsEachBlockWhereItIs() =>
        Assert.Equal("plain\n\n- a\n- b\n  - b1\n  - b2\n", SortText(PlainThenList, arrangement: BlockArrangement.InPlace));

    [Fact]
    public void Sort_ByFirstLine_ArrangesTheSortedBlocks_AndKeepsBlankLinesBetweenThem() =>
        Assert.Equal("- a\n- b\n  - b1\n  - b2\n\nplain\n", SortText(PlainThenList));

    [Fact]
    public void Sort_UncheckedContents_AreLeftInTheirOrder() =>
        Assert.Equal("- b\n- a\n\nplain", SortText("plain\n\n- b\n- a", contents: SortContents.None));

    [Fact]
    public void Sort_BlocksWithoutABlankLineBetweenThem_MoveTogether() =>
        Assert.Equal("# Alpha\ntext a\n\n# Zeta\ntext z", SortText("# Zeta\ntext z\n\n# Alpha\ntext a"));

    [Fact]
    public void Sort_TableRows_SortBelowTheHeader() =>
        Assert.Equal("| h |\n|---|\n| a |\n| b |", SortText("| h |\n|---|\n| b |\n| a |"));

    [Fact]
    public void Sort_ATable_IsArrangedByItsHeader() =>
        Assert.Equal("| h |\n|---|\n| b |\n| a |\n\nzebra", SortText("zebra\n\n| h |\n|---|\n| b |\n| a |", contents: SortContents.None));

    [Theory]
    [InlineData("```\nb\n\na\n```", "```\na\n\nb\n```")]
    [InlineData("```\nb\na", "```\na\nb")]
    [InlineData("    b\n    a", "    a\n    b")]
    public void Sort_CodeLines_SortBetweenTheFences_AndBlankLinesStay(string code, string expected) =>
        Assert.Equal(expected, SortText(code));

    [Fact]
    public void Sort_ACodeBlock_IsArrangedByItsFirstLineOfCode() =>
        Assert.Equal("```\na\nb\n```\n\nzz", SortText("zz\n\n```\nb\na\n```"));

    [Fact]
    public void Sort_QuoteContents_SortAsTheirOwnBlocks() =>
        Assert.Equal("> - x\n>   - a\n>   - b", SortText("> - x\n>   - b\n>   - a"));

    [Fact]
    public void Sort_UncheckedQuote_IsLeftAlone() =>
        Assert.Null(SortText("> b\n>\n> a", contents: SortContents.ListItems));

    [Fact]
    public void Sort_DefinitionsMarkdigTakesOut_StayWhole_AndShowNoText() =>
        Assert.Equal("[b]: b.md\n[a]: a.md\n\napple\n\nzebra", SortText("zebra\n\n[b]: b.md\n[a]: a.md\n\napple"));

    [Fact]
    public void Sort_AnEmptyCodeBlock_ShowsNoText() =>
        Assert.Equal("```\n```\n\nzz", SortText("zz\n\n```\n```"));

    [Fact]
    public void Sort_SelectingOnlyABlankLineInAList_ChangesNothing() =>
        Assert.Null(LineSorter.Sort("- b\n\n- a", 4, 5, Options()));

    // Selection

    [Fact]
    public void Sort_Selection_SortsOnlyTheTouchedLinesAndSelectsThem() =>
        Assert.Equal("z\n\n«a\n\nb\n\nc»\n\ny", Sort("z\n\nc«\n\nb\n\na»\n\ny"));

    [Fact]
    public void Sort_SelectionEndingAtALineStart_LeavesThatLineOut() =>
        Assert.Equal("z\n\n«b\n\nc»\na", Sort("z\n\nc«\n\nb\n»a"));

    [Fact]
    public void Sort_SelectionInsideAList_SortsTheSelectedItems() =>
        Assert.Equal("- c\n«- a\n- b»", Sort("- c\n- «b\n- a»"));

    [Fact]
    public void Sort_CursorStaysWhereItWas() =>
        Assert.Equal("a\n\nb|", Sort("b\n\na|"));

    // Planning

    [Fact]
    public void Plan_MixedBlocks_NeedAChoice()
    {
        var plan = Plan(PlainThenList);

        Assert.True(plan.NeedsChoice);
        Assert.Equal(SortContents.ListItems, plan.ContentKinds);
    }

    [Theory]
    [InlineData("a\n\nb\n\nc")]
    [InlineData("- b\n- a")]
    [InlineData("plain")]
    public void Plan_OnlyParagraphsOrOneBlock_NeedsNoChoice(string text) =>
        Assert.False(Plan(text).NeedsChoice);

    [Fact]
    public void Plan_LooksInsideQuotes()
    {
        var plan = Plan("> text\n>\n> - b\n> - a");

        Assert.True(plan.NeedsChoice);
        Assert.Equal(SortContents.Quotes | SortContents.ListItems, plan.ContentKinds);
    }

    [Fact]
    public void Plan_OffersOnlyBlocksWithSomethingToSort() =>
        Assert.Equal(SortContents.TableRows | SortContents.Code, Plan("# H\n\n| h |\n|---|\n| a |\n\n```\nx\n```").ContentKinds);

    [Fact]
    public void Plan_OnlyFrontMatter_HasNothingToSort() =>
        Assert.Null(LineSorter.Plan("---\na: 1\n---", 0, 0, SortScope.Note));

    // Lists around the cursor

    [Fact]
    public void SortList_NoSelection_SortsOnlyTheListAroundTheCursor() =>
        Assert.Equal("zebra\napple\n\n- a\n- b\n  - b1\n  - b2\n\nmango", SortList("zebra\napple\n\n- b\n  - b2|\n  - b1\n- a\n\nmango"));

    [Fact]
    public void SortList_Shallow_LeavesChildrenInTheirOrder() =>
        Assert.Equal("- a\n- b\n  - b2\n  - b1", SortList("- b|\n  - b2\n  - b1\n- a", levels: 1));

    [Fact]
    public void SortList_CursorInTheSecondList_SortsOnlyThatList() =>
        Assert.Equal("- b\n  - b1\n\ntext\n\n- c\n- d", SortList("- b\n  - b1\n\ntext\n\n- d|\n- c"));

    [Fact]
    public void SortList_CursorOutsideAList_DoesNothing() =>
        Assert.Null(SortList("b|\n\na\n\n- d\n- c"));

    [Fact]
    public void SortList_InsideAQuote_SortsTheQuotedList() =>
        Assert.Equal("> - a\n> - b", SortList("> - b|\n> - a"));

    [Theory]
    [InlineData("text|\n\n- item", false)]
    [InlineData("text\n\n- it|em", true)]
    [InlineData("- outer\n  - inn|er", true)]
    [InlineData("> - quo|ted", true)]
    [InlineData("te«xt\n\n- it»em", true)]
    [InlineData("- item\n\nte|xt", false)]
    [InlineData("- outer\n  - inner\n\nte|xt", false)]
    public void IsInList_ChecksTheLinesTheSelectionTouches(string marked, bool expected)
    {
        var (text, from, to) = Marked.Unmark(marked);
        Assert.Equal(expected, LineSorter.IsInList(text, from, to));
    }

    [Theory]
    [InlineData(ThreeLevels, 3)]
    [InlineData("- a\n  wrapped text\n- b", 1)]
    [InlineData("- a\n  text\n  - nested", 2)]
    public void LevelCount_CountsLevelsThatHoldListItems(string list, int levels) =>
        Assert.Equal(levels, LineSorter.LevelCount(list, 0, 0, SortScope.List));

    [Fact]
    public void LevelCount_OutsideAList_IsZero()
    {
        Assert.Equal(0, LineSorter.LevelCount("plain\ntext", 0, 0, SortScope.List));
        Assert.Equal(0, LineSorter.LevelCount("plain\ntext", 0, 0, SortScope.Note));
    }

    [Fact]
    public void LevelCount_BlankSelection_IsZero() =>
        Assert.Equal(0, LineSorter.LevelCount("a\n\n\nb", 2, 3, SortScope.List));
}
