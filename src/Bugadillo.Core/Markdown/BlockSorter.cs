using System.Text.RegularExpressions;
using Markdig;
using Markdig.Extensions.Tables;
using Markdig.Syntax;

namespace Bugadillo.Core.Markdown;

internal enum BlockKind
{
    Paragraph,
    List,
    Table,
    Code,
    Quote,
    Other,
}

// A top-level Markdown block, as line numbers, cut to the lines being sorted. Sortable lines are the ones whose
// order may change: a table's rows below its header, a fenced code block's lines between its fences, and every
// line of a paragraph, list, quote, or indented code block. Other blocks (headings, rules, HTML) have none.
internal sealed record SortBlock(BlockKind Kind, int First, int Last, int SortableFirst, int SortableLast)
{
    public bool HasSortableLines => SortableFirst <= SortableLast;
}

// Sorts a range of lines block by block. Lines never move from one block to another. Each block's contents are
// sorted where it is; then, when blocks are arranged by their first line, groups of blocks with no blank line
// between them (a heading and its paragraph, say) move together, and the blank lines between groups stay put.
internal static partial class BlockSorter
{
    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
        .UsePreciseSourceLocation()
        .UseYamlFrontMatter()
        .UsePipeTables()
        .Build();

    // Trailing spaces, a backslash, or a <br> end a line with a hard break, so the next line starts a new item.
    [GeneratedRegex(@"(?: {2,}|\\|<br\s*/?>)[ \t]*$", RegexOptions.IgnoreCase)]
    private static partial Regex HardBreakPattern();

    [GeneratedRegex(@"^ {0,3}> ?")]
    private static partial Regex QuoteMarkerPattern();

    private sealed record Chunk(int First, int Last, string Key);

    public static string[] Sort(string[] lines, int first, int last, SortOptions options)
    {
        var blocks = Blocks(lines, first, last);
        var sorted = (string[])lines.Clone();
        foreach (var block in blocks)
        {
            SortWithin(block, lines, options).CopyTo(sorted, block.First);
        }

        return options.Arrangement == BlockArrangement.ByFirstLine ? ArrangedByFirstLine(sorted, first, last, blocks, options.Descending) : sorted;
    }

    // Whether the user should choose how to sort: several blocks, not all of them paragraphs, here or in a quote.
    public static bool NeedsChoice(string[] lines, int first, int last)
    {
        var blocks = Blocks(lines, first, last);
        var mixed = blocks.Count > 1 && blocks.Any(block => block.Kind != BlockKind.Paragraph);
        return mixed || blocks.Where(block => block.Kind == BlockKind.Quote).Any(quote => NeedsChoice(QuoteContents(lines, quote), 0, quote.Last - quote.First));
    }

    // The kinds of block, here or in a quote, whose contents could be sorted.
    public static SortContents ContentKinds(string[] lines, int first, int last)
    {
        var kinds = SortContents.None;
        foreach (var block in Blocks(lines, first, last).Where(block => block.HasSortableLines))
        {
            kinds |= block.Kind switch
            {
                BlockKind.List => SortContents.ListItems,
                BlockKind.Table => SortContents.TableRows,
                BlockKind.Code => SortContents.Code,
                BlockKind.Quote => SortContents.Quotes | ContentKinds(QuoteContents(lines, block), 0, block.Last - block.First),
                _ => SortContents.None,
            };
        }

        return kinds;
    }

    public static List<SortBlock> Blocks(string[] lines, int first, int last)
    {
        var lineStarts = LineStarts(lines);
        var document = Markdig.Markdown.Parse(string.Join("\n", lines), Pipeline);
        var blocks = new List<SortBlock>();
        foreach (var node in document.Where(node => node is not LinkReferenceDefinitionGroup))
        {
            var block = Describe(node, LineOf(lineStarts, node.Span.Start), LineOf(lineStarts, EndOf(node)));
            if (block.First <= last && block.Last >= first)
            {
                blocks.Add(block with
                {
                    First = Math.Max(block.First, first),
                    Last = Math.Min(block.Last, last),
                    SortableFirst = Math.Max(block.SortableFirst, first),
                    SortableLast = Math.Min(block.SortableLast, last),
                });
            }
        }

        return WithUncoveredLines(blocks, lines, first, last);
    }

    private static SortBlock Describe(Block node, int first, int last) => node switch
    {
        ParagraphBlock => new(BlockKind.Paragraph, first, last, first, last),
        ListBlock => new(BlockKind.List, first, last, first, last),
        QuoteBlock => new(BlockKind.Quote, first, last, first, last),
        Table => new(BlockKind.Table, first, last, first + 2, last),
        FencedCodeBlock fenced => new(BlockKind.Code, first, last, first + 1, fenced.ClosingFencedCharCount > 0 ? last - 1 : last),
        CodeBlock => new(BlockKind.Code, first, last, first, last),
        _ => new(BlockKind.Other, first, last, first, first - 1),
    };

    // Lines Markdig takes out of the document, such as link reference and footnote definitions, become blocks
    // of their own that are never sorted inside.
    private static List<SortBlock> WithUncoveredLines(List<SortBlock> blocks, string[] lines, int first, int last)
    {
        var covered = new bool[lines.Length];
        foreach (var block in blocks)
        {
            Array.Fill(covered, true, block.First, block.Last - block.First + 1);
        }

        for (var line = first; line <= last; line++)
        {
            if (covered[line] || IsBlank(lines[line]))
            {
                continue;
            }

            var end = line;
            while (end + 1 <= last && !covered[end + 1] && !IsBlank(lines[end + 1]))
            {
                end++;
            }

            blocks.Add(new SortBlock(BlockKind.Other, line, end, line, line - 1));
            line = end;
        }

        return blocks.OrderBy(block => block.First).ToList();
    }

    private static string[] SortWithin(SortBlock block, string[] lines, SortOptions options)
    {
        var blockLines = lines[block.First..(block.Last + 1)];
        if (!block.HasSortableLines)
        {
            return blockLines;
        }

        var start = block.SortableFirst - block.First;
        var sortable = blockLines[start..(block.SortableLast - block.First + 1)];
        var contents = options.Contents;
        IReadOnlyList<string> sorted = block.Kind switch
        {
            BlockKind.Paragraph => SortParagraph(sortable, options.Descending),
            BlockKind.List when contents.HasFlag(SortContents.ListItems) => ListItemSorter.Sort(sortable, options.Descending, options.Levels),
            BlockKind.Table when contents.HasFlag(SortContents.TableRows) => NaturalComparer.Sort(sortable, SortKeys.TableRow, options.Descending),
            BlockKind.Code when contents.HasFlag(SortContents.Code) => SortSkippingBlankLines(sortable, SortKeys.Code, options.Descending),
            BlockKind.Quote when contents.HasFlag(SortContents.Quotes) => SortQuote(sortable, options),
            _ => sortable,
        };

        for (var index = 0; index < sorted.Count; index++)
        {
            blockLines[start + index] = sorted[index];
        }

        return blockLines;
    }

    // A paragraph is one item unless hard line breaks split it. Each item keeps its place's line break, so the
    // last item still ends the paragraph.
    private static IReadOnlyList<string> SortParagraph(string[] lines, bool descending)
    {
        var items = new List<List<string>>();
        var current = new List<string>();
        foreach (var line in lines)
        {
            current.Add(line);
            if (HardBreakPattern().IsMatch(line))
            {
                items.Add(current);
                current = [];
            }
        }

        if (current.Count > 0)
        {
            items.Add(current);
        }

        var breaks = items.Select(item => HardBreakPattern().Match(item[^1]).Value).ToList();
        var withoutBreaks = items.Select((item, idx) => item[..^1].Append(item[^1][..^breaks[idx].Length]).ToList()).ToList();
        var ordered = NaturalComparer.Sort(withoutBreaks, item => SortKeys.Text(string.Join(" ", item)), descending);
        return ordered.SelectMany((item, idx) => item[..^1].Append(item[^1] + breaks[idx])).ToList();
    }

    private static List<string> SortSkippingBlankLines(string[] lines, Func<string, string> key, bool descending)
    {
        var ordered = new Queue<string>(NaturalComparer.Sort(lines.Where(line => !IsBlank(line)), key, descending));
        return lines.Select(line => IsBlank(line) ? line : ordered.Dequeue()).ToList();
    }

    // A quote's contents are sorted as a document of their own, without the quote markers, which stay in place.
    private static IReadOnlyList<string> SortQuote(string[] lines, SortOptions options)
    {
        var markers = lines.Select(line => QuoteMarkerPattern().Match(line).Value).ToList();
        var contents = lines.Select((line, idx) => line[markers[idx].Length..]).ToArray();
        return Sort(contents, 0, contents.Length - 1, options).Select((line, idx) => markers[idx] + line).ToList();
    }

    private static string[] QuoteContents(string[] lines, SortBlock quote) =>
        lines[quote.First..(quote.Last + 1)].Select(line => line[QuoteMarkerPattern().Match(line).Length..]).ToArray();

    private static string[] ArrangedByFirstLine(string[] lines, int first, int last, List<SortBlock> blocks, bool descending)
    {
        var chunks = Chunks(lines, blocks);
        var ordered = NaturalComparer.Sort(chunks, chunk => chunk.Key, descending);
        var region = new List<string>();
        var position = first;
        for (var index = 0; index < chunks.Count; index++)
        {
            region.AddRange(lines[position..chunks[index].First]);
            region.AddRange(lines[ordered[index].First..(ordered[index].Last + 1)]);
            position = chunks[index].Last + 1;
        }

        region.AddRange(lines[position..(last + 1)]);
        return [.. lines[..first], .. region, .. lines[(last + 1)..]];
    }

    // Blocks with no blank line between them move as one, keyed by the first block's first shown line.
    private static List<Chunk> Chunks(string[] lines, List<SortBlock> blocks)
    {
        var chunks = new List<Chunk>();
        foreach (var block in blocks)
        {
            if (chunks.Count > 0 && chunks[^1].Last + 1 == block.First)
            {
                chunks[^1] = chunks[^1] with { Last = block.Last };
            }
            else
            {
                chunks.Add(new Chunk(block.First, block.Last, FirstLineKey(lines, block)));
            }
        }

        return chunks;
    }

    private static string FirstLineKey(string[] lines, SortBlock block) => block.Kind switch
    {
        BlockKind.Table => SortKeys.TableRow(lines[block.First]),
        BlockKind.Code => block.HasSortableLines ? SortKeys.Code(lines[block.SortableFirst]) : "",
        _ => SortKeys.Text(lines[block.First]),
    };

    private static int[] LineStarts(string[] lines)
    {
        var starts = new int[lines.Length];
        for (var index = 1; index < lines.Length; index++)
        {
            starts[index] = starts[index - 1] + lines[index - 1].Length + 1;
        }

        return starts;
    }

    private static int LineOf(int[] lineStarts, int position)
    {
        var index = Array.BinarySearch(lineStarts, position);
        return index >= 0 ? index : ~index - 1;
    }

    // Markdig's span for a code fence that is never closed covers only the opening line, though everything after it is code.
    private static int EndOf(Block node) =>
        node is LeafBlock { Lines.Count: > 0 } leaf ? Math.Max(node.Span.End, leaf.Lines.Lines[leaf.Lines.Count - 1].Slice.End) : node.Span.End;

    private static bool IsBlank(string line) => string.IsNullOrWhiteSpace(line);
}
