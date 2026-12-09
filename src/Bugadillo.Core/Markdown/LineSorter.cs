using Markdig.Extensions.Yaml;
using Markdig.Syntax;

namespace Bugadillo.Core.Markdown;

// What Sort covers when nothing is selected: the whole note, or the list around the cursor.
public enum SortScope
{
    Note,
    List,
}

// With several blocks: sort each block's contents where the block is, or also arrange the blocks by their first line.
public enum BlockArrangement
{
    InPlace,
    ByFirstLine,
}

// Which blocks have their contents sorted. Paragraphs split by hard line breaks are always sorted.
[Flags]
public enum SortContents
{
    None = 0,
    ListItems = 1,
    TableRows = 2,
    Code = 4,
    Quotes = 8,
    All = ListItems | TableRows | Code | Quotes,
}

// Levels limits how many levels of a list are sorted (1 sorts only the top level); null sorts every level.
public sealed record SortOptions(
    bool Descending,
    int? Levels = null,
    BlockArrangement Arrangement = BlockArrangement.ByFirstLine,
    SortContents Contents = SortContents.All);

// NeedsChoice is true when the user should choose how to sort: several blocks, not all of them paragraphs.
// ContentKinds says which kinds of block there are to offer.
public sealed record SortPlan(bool NeedsChoice, SortContents ContentKinds);

// Sorts the lines the selection touches. With no selection it sorts the whole note (after any front matter), or
// for SortScope.List the list around the cursor. See BlockSorter for how blocks are kept apart and SortKeys for
// what is compared.
public static class LineSorter
{
    private sealed record LineRegion(string[] Lines, int First, int Last, TextRange Range);

    public static SortPlan? Plan(string text, int selectionFrom, int selectionTo, SortScope scope)
    {
        if (Region(text, selectionFrom, selectionTo, scope) is not { } region)
        {
            return null;
        }

        return new SortPlan(
            BlockSorter.NeedsChoice(region.Lines, region.First, region.Last),
            BlockSorter.ContentKinds(region.Lines, region.First, region.Last));
    }

    // Returns null when there is nothing to sort or the order wouldn't change.
    public static SelectionEdit? Sort(string text, int selectionFrom, int selectionTo, SortOptions options, SortScope scope = SortScope.Note)
    {
        if (Region(text, selectionFrom, selectionTo, scope) is not { } region)
        {
            return null;
        }

        var sortedLines = BlockSorter.Sort(region.Lines, region.First, region.Last, options);
        var sorted = string.Join("\n", sortedLines[region.First..(region.Last + 1)]);
        var regionText = text[region.Range.Start..region.Range.End];
        if (sorted == regionText)
        {
            return null;
        }

        var edit = new TextEdit(region.Range.Start, region.Range.End, sorted);
        if (selectionFrom != selectionTo)
        {
            return new SelectionEdit(edit, region.Range.Start, region.Range.Start + sorted.Length);
        }

        var cursor = Math.Min(selectionFrom, region.Range.Start + sorted.Length);
        return new SelectionEdit(edit, cursor, cursor);
    }

    // Whether any line the selection (or the cursor) touches is part of a list.
    public static bool IsInList(string text, int selectionFrom, int selectionTo)
    {
        var touched = SelectedLines(text, selectionFrom, selectionTo);
        return Lists(text).Any(list => list.Start <= touched.End && touched.Start <= list.End);
    }

    // How many levels of list items a list sort could sort in the same region.
    public static int LevelCount(string text, int selectionFrom, int selectionTo, SortScope scope) =>
        Region(text, selectionFrom, selectionTo, scope) is { } region
            ? ListItemSorter.LevelCount(region.Lines[region.First..(region.Last + 1)])
            : 0;

    private static LineRegion? Region(string text, int selectionFrom, int selectionTo, SortScope scope)
    {
        if (TextRegion(text, selectionFrom, selectionTo, scope) is not { } range)
        {
            return null;
        }

        var start = Math.Max(range.Start, AfterFrontMatter(text));
        if (start > range.End)
        {
            return null;
        }

        var lines = text.Split('\n');
        var first = text.AsSpan(0, start).Count('\n');
        var last = first + text.AsSpan(start, range.End - start).Count('\n');
        return new LineRegion(lines, first, last, new TextRange(start, range.End));
    }

    private static TextRange? TextRegion(string text, int selectionFrom, int selectionTo, SortScope scope)
    {
        if (selectionFrom != selectionTo)
        {
            return SelectedLines(text, selectionFrom, selectionTo);
        }

        if (scope == SortScope.Note)
        {
            return new TextRange(0, text.Length);
        }

        foreach (var list in Lists(text))
        {
            if (list.Start <= selectionFrom && selectionFrom <= list.End)
            {
                return list;
            }
        }

        return null;
    }

    private static TextRange SelectedLines(string text, int selectionFrom, int selectionTo)
    {
        var lines = TextLines.LinesTouching(text, new TextRange(selectionFrom, selectionTo));
        return new TextRange(lines[0].Start, lines[^1].End);
    }

    // The start of the line after any front matter; past the end of the text when nothing follows it.
    private static int AfterFrontMatter(string text)
    {
        var frontMatter = LiteralRegions.Structure(text).FirstOrDefault(entry => entry.Node is YamlFrontMatterBlock);
        return frontMatter is null ? 0 : frontMatter.Range.End + 1;
    }

    // The whole lines of every list that isn't inside another list.
    private static IEnumerable<TextRange> Lists(string text) =>
        LiteralRegions.Structure(text)
            .Where(entry => entry.Node is ListBlock list && !IsNestedList(list))
            .Select(entry => new TextRange(TextLines.LineAt(text, entry.Range.Start).Start, TextLines.LineAt(text, entry.Range.End - 1).End));

    private static bool IsNestedList(ListBlock list)
    {
        for (var parent = list.Parent; parent is not null; parent = parent.Parent)
        {
            if (parent is ListBlock)
            {
                return true;
            }
        }

        return false;
    }
}
