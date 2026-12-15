using System.Text;
using System.Text.RegularExpressions;
using Markdig;
using Markdig.Extensions.Footnotes;
using Markdig.Extensions.Tables;
using Markdig.Extensions.TaskLists;
using Markdig.Extensions.Yaml;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace Bugadillo.Core.Markdown;

public enum FootnoteClearing
{
    Keep,
    RemoveReferences,
    InlineText,
}

public enum TableCellSeparator
{
    Space,
    AlignedSpaces,
    Tab,
}

// Removes Markdown formatting from the selection, or from the current line with no selection, leaving the text
// as the preview reads it. Comments, front matter, and link reference definitions are kept. The rules are in
// docs/design.md under "Clear formatting".
public static partial class ClearFormatting
{
    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
        .UsePreciseSourceLocation()
        .UseYamlFrontMatter()
        .UsePipeTables()
        .UseEmphasisExtras()
        .UseFootnotes()
        .UseTaskLists()
        .Use<PageBreakExtension>()
        .Build();

    [GeneratedRegex(@"\G(?:[-*+]|\d{1,9}[.)])(?:[ \t]+|$)")]
    private static partial Regex ListMarkerPattern();

    [GeneratedRegex(@"\G\[[ xX]\](?:[ \t]+|$)")]
    private static partial Regex TaskMarkerPattern();

    [GeneratedRegex(@"\G#{1,6}(?:[ \t]+|$)")]
    private static partial Regex HeadingMarkerPattern();

    [GeneratedRegex(@"[ \t]+#+[ \t]*$")]
    private static partial Regex HeadingClosingPattern();

    [GeneratedRegex(@"<(?!!--)[^<>\n]*>")]
    private static partial Regex HtmlTagPattern();

    private const string AlignedColumnGap = "  ";

    [GeneratedRegex(@"\s*\n\s*")]
    private static partial Regex LineBreakWithIndentPattern();

    public static bool HasFootnoteReferences(string text, int selectionFrom, int selectionTo)
    {
        var section = TextLines.SelectionOrLineContent(text, selectionFrom, selectionTo);
        return Markdig.Markdown.Parse(text, Pipeline).Descendants<FootnoteLink>()
            .Any(link => !link.IsBackLink && Overlaps(RangeOf(link), section));
    }

    // Null when nothing in the section is formatted.
    public static SelectionEdit? Clear(string text, int selectionFrom, int selectionTo, FootnoteClearing footnotes, TableCellSeparator separator)
    {
        var section = TextLines.SelectionOrLineContent(text, selectionFrom, selectionTo);
        if (section.Start == section.End)
        {
            return null;
        }

        var clearing = new Clearing(text, section, Markdig.Markdown.Parse(text, Pipeline), footnotes, separator);
        return clearing.Run(selectionFrom, selectionTo);
    }

    private static TextRange RangeOf(MarkdownObject node) => new(node.Span.Start, node.Span.End + 1);

    private static bool Overlaps(TextRange range, TextRange section) => range.Start < section.End && section.Start < range.End;

    private sealed record Replacement(int Start, int End, string Text, int Order);

    // A delimiter to put back at the edge of the section, so formatting that continues outside it stays valid.
    // It moves away from the section past whitespace and removed text; if that reaches its own delimiter, the
    // formatting outside is empty and that delimiter is removed instead.
    private sealed record BoundaryDelimiter(int Anchor, bool IsClosing, string Text, int Depth, int Limit, TextRange FallbackRemoval);

    private sealed class Clearing(string text, TextRange section, MarkdownDocument document, FootnoteClearing footnotes, TableCellSeparator separator)
    {
        private readonly List<Replacement> replacements = [];
        private readonly List<BoundaryDelimiter> boundaries = [];
        private readonly List<TextRange> skipped = [];
        private readonly IReadOnlyList<TextRange> touchedLines = TextLines.LinesTouching(text, section);

        private TextRange TouchedRange => new(touchedLines[0].Start, touchedLines[^1].End);

        public SelectionEdit? Run(int selectionFrom, int selectionTo)
        {
            ClearBlocks();
            ClearLinePrefixes();
            foreach (var leaf in document.Descendants<LeafBlock>().Where(leaf => leaf.Inline is not null && !IsSkipped(leaf)))
            {
                ClearInlines(leaf.Inline!, depth: 0);
            }

            ResolveBoundaries();
            if (replacements.Count == 0)
            {
                return null;
            }

            var ordered = replacements.OrderBy(replacement => replacement.Start).ThenBy(replacement => replacement.Order).ToList();
            var (updated, map) = Apply(ordered);
            var edit = TextEdit.Between(text, updated);
            return edit is null ? null : new SelectionEdit(edit, map(selectionFrom, false), map(selectionTo, true));
        }

        private void ClearBlocks()
        {
            foreach (var block in document.Descendants<Block>().Where(block => Touches(block) && !IsSkipped(block)))
            {
                switch (block)
                {
                    case YamlFrontMatterBlock or LinkReferenceDefinition or HtmlBlock { Type: HtmlBlockType.Comment }:
                        skipped.Add(RangeOf(block));
                        break;
                    case Table table:
                        ConvertTable(table);
                        break;
                    case FencedCodeBlock fenced:
                        RemoveLine(TextLines.LineAt(text, fenced.Span.Start));
                        if (fenced.ClosingFencedCharCount > 0 && TextLines.LineAt(text, fenced.Span.End).Start != TextLines.LineAt(text, fenced.Span.Start).Start)
                        {
                            RemoveLine(TextLines.LineAt(text, fenced.Span.End));
                        }

                        break;
                    case HeadingBlock { IsSetext: true } setext:
                        var underline = TextLines.LineAt(text, setext.Span.End);
                        Remove(underline.Start - 1, underline.End);
                        break;
                    case ThematicBreakBlock or PageBreakBlock:
                        RemoveLine(TextLines.LineAt(text, block.Span.Start));
                        break;
                    case HtmlBlock html:
                        RemoveHtmlTags(html);
                        break;
                }
            }
        }

        private void ConvertTable(Table table)
        {
            var cells = table.OfType<TableRow>()
                .Select(row => row.OfType<TableCell>().Select(cell => CellText(cell).Trim()).ToList())
                .ToList();
            var rows = separator == TableCellSeparator.AlignedSpaces
                ? AlignedRows(cells, table.ColumnDefinitions)
                : cells.Select(row => string.Join(separator == TableCellSeparator.Tab ? "\t" : " ", row));
            replacements.Add(new Replacement(table.Span.Start, table.Span.End + 1, string.Join("\n", rows), 0));
            skipped.Add(RangeOf(table));
        }

        // Each cell is padded to its column's widest cell, following the column's alignment marker.
        private static IEnumerable<string> AlignedRows(List<List<string>> cells, List<TableColumnDefinition> columns)
        {
            var columnCount = cells.Max(row => row.Count);
            var widths = Enumerable.Range(0, columnCount)
                .Select(column => cells.Where(row => column < row.Count).Max(row => DisplayWidth.Of(row[column])))
                .ToList();
            return cells.Select(row => string.Join(AlignedColumnGap, row.Select((cell, column) =>
                Pad(cell, widths[column], column < columns.Count ? columns[column].Alignment : null))).TrimEnd());
        }

        private static string Pad(string cell, int width, TableColumnAlign? alignment)
        {
            var padding = width - DisplayWidth.Of(cell);
            var before = alignment switch
            {
                TableColumnAlign.Right => padding,
                TableColumnAlign.Center => padding / 2,
                _ => 0,
            };
            return new string(' ', before) + cell + new string(' ', padding - before);
        }

        private string CellText(TableCell cell) =>
            string.Concat(cell.OfType<LeafBlock>().Where(leaf => leaf.Inline is not null).Select(leaf => PlainText(leaf.Inline!)));

        private void RemoveHtmlTags(HtmlBlock html)
        {
            foreach (var line in touchedLines.Where(line => line.Start >= html.Span.Start && line.Start <= html.Span.End))
            {
                foreach (Match tag in HtmlTagPattern().Matches(text[line.Start..line.End]))
                {
                    Remove(line.Start + tag.Index, line.Start + tag.Index + tag.Length);
                }
            }
        }

        private void ClearLinePrefixes()
        {
            foreach (var line in touchedLines.Where(line => !IsSkipped(line) && line.Start < line.End))
            {
                var containers = document.Descendants<Block>().Where(block => Contains(block, line)).ToList();
                var prefixEnd = IsCodeContent(containers, line)
                    ? CodePrefixEnd(containers, line)
                    : MarkerPrefixEnd(containers, line);

                if (prefixEnd > line.Start)
                {
                    Remove(line.Start, prefixEnd);
                }

                if (containers.Any(block => block is HeadingBlock { IsSetext: false } && StartsOn(block, line))
                    && HeadingClosingPattern().Match(text[prefixEnd..line.End]) is { Success: true } closing)
                {
                    Remove(prefixEnd + closing.Index, line.End);
                }
            }
        }

        private int MarkerPrefixEnd(List<Block> containers, TextRange line)
        {
            var quotes = containers.Count(block => block is QuoteBlock);
            var itemStarts = containers.Count(block => block is ListItemBlock && StartsOn(block, line));
            var inList = containers.Any(block => block is ListItemBlock);
            var isHeading = containers.Any(block => block is HeadingBlock { IsSetext: false } && StartsOn(block, line));
            if (quotes == 0 && !inList && !isHeading)
            {
                return line.Start;
            }

            var position = line.Start;
            while (true)
            {
                position = SkipSpaces(position, line.End);
                if (quotes > 0 && position < line.End && text[position] == '>')
                {
                    quotes--;
                    position++;
                    position = position < line.End && text[position] == ' ' ? position + 1 : position;
                }
                else if (itemStarts > 0 && ListMarkerPattern().Match(text, position) is { Success: true } marker && marker.Index + marker.Length <= line.End)
                {
                    itemStarts--;
                    position += marker.Length;
                }
                else
                {
                    break;
                }
            }

            if (containers.Any(block => block is ListItemBlock item && StartsOn(item, line) && StartsWithTask(item))
                && TaskMarkerPattern().Match(text, position) is { Success: true } task)
            {
                position += task.Length;
            }

            if (isHeading && HeadingMarkerPattern().Match(text, position) is { Success: true } heading)
            {
                position += heading.Length;
            }

            return Math.Min(position, line.End);
        }

        // Code keeps its own indentation: only the quote markers and list indentation around it go, and an
        // indented code block loses the four spaces that made it code.
        private int CodePrefixEnd(List<Block> containers, TextRange line)
        {
            var position = line.Start;
            for (var quote = containers.Count(block => block is QuoteBlock); quote > 0; quote--)
            {
                var marker = SkipSpaces(position, Math.Min(line.End, position + 3));
                if (marker >= line.End || text[marker] != '>')
                {
                    break;
                }

                position = marker + 1 < line.End && text[marker + 1] == ' ' ? marker + 2 : marker + 1;
            }

            var listIndent = containers.OfType<ListItemBlock>().Sum(item => item.ColumnWidth);
            var codeIndent = containers.Any(block => block is CodeBlock and not FencedCodeBlock) ? 4 : 0;
            return SkipSpaces(position, Math.Min(line.End, position + listIndent + codeIndent));
        }

        private bool IsCodeContent(List<Block> containers, TextRange line) =>
            containers.Any(block => block is CodeBlock and not FencedCodeBlock)
            || containers.Any(block => block is FencedCodeBlock && !StartsOn(block, line) && TextLines.LineAt(text, block.Span.End).Start != line.Start);

        private static bool StartsWithTask(ListItemBlock item) =>
            item.FirstOrDefault() is ParagraphBlock { Inline.FirstChild: TaskList };

        private void ClearInlines(ContainerInline container, int depth)
        {
            foreach (var inline in container.ToList())
            {
                ClearInline(inline, depth);
            }
        }

        private void ClearInline(Inline inline, int depth)
        {
            var range = RangeOf(inline);
            switch (inline)
            {
                case HtmlInline html when html.Tag.StartsWith(HtmlComments.Open, StringComparison.Ordinal):
                    break;
                case HtmlInline when Overlaps(range, section):
                    Remove(range.Start, range.End);
                    break;
                case EmphasisInline emphasis:
                    ClearDelimited(range, emphasis.DelimiterCount, ContentEnd(emphasis, range.Start + emphasis.DelimiterCount), depth);
                    ClearInlines(emphasis, depth + 1);
                    break;
                case CodeInline code:
                    ClearDelimited(range, code.DelimiterCount, range.End - code.DelimiterCount, depth);
                    break;
                case LinkInline { IsImage: true } image when Overlaps(range, section):
                    replacements.Add(new Replacement(range.Start, range.End, PlainText(image), 0));
                    break;
                case LinkInline { IsImage: false, IsAutoLink: false } link:
                    ClearDelimited(range, 1, ContentEnd(link, range.Start + 1), depth);
                    ClearInlines(link, depth + 1);
                    break;
                case AutolinkInline when Overlaps(range, section):
                    Remove(range.Start, range.Start + 1);
                    Remove(range.End - 1, range.End);
                    break;
                case LineBreakInline { IsHard: true } lineBreak:
                    ClearHardLineBreak(lineBreak);
                    break;
                case FootnoteLink { IsBackLink: false } footnote when Overlaps(range, section):
                    ClearFootnoteReference(footnote, range);
                    break;
            }
        }

        // The end of a container's content: where its children end, or just after its opening delimiter when empty.
        private static int ContentEnd(ContainerInline container, int contentStart) =>
            container.LastChild is { } last ? last.Span.End + 1 : contentStart;

        private void ClearDelimited(TextRange range, int openingLength, int contentEnd, int depth)
        {
            var opening = new TextRange(range.Start, range.Start + openingLength);
            var closing = new TextRange(contentEnd, range.End);
            var openingInside = Overlaps(opening, section);
            var closingInside = Overlaps(closing, section);
            var sectionInContent = section.Start >= opening.End && section.End <= closing.Start;

            if (openingInside && closingInside)
            {
                Remove(opening.Start, opening.End);
                Remove(closing.Start, closing.End);
            }
            else if (openingInside)
            {
                Remove(opening.Start, opening.End);
                boundaries.Add(new BoundaryDelimiter(section.End, false, text[opening.Start..opening.End], depth, closing.Start, closing));
            }
            else if (closingInside)
            {
                Remove(closing.Start, closing.End);
                boundaries.Add(new BoundaryDelimiter(section.Start, true, text[closing.Start..closing.End], depth, opening.End, opening));
            }
            else if (sectionInContent)
            {
                boundaries.Add(new BoundaryDelimiter(section.Start, true, text[closing.Start..closing.End], depth, opening.End, opening));
                boundaries.Add(new BoundaryDelimiter(section.End, false, text[opening.Start..opening.End], depth, closing.Start, closing));
            }
        }

        private void ClearHardLineBreak(LineBreakInline lineBreak)
        {
            var newline = text.IndexOf('\n', Math.Max(0, lineBreak.Span.Start - 1));

            var start = newline;
            while (start > 0 && (text[start - 1] == ' ' || (lineBreak.IsBackslash && start == newline && text[start - 1] == '\\')))
            {
                start--;
            }

            if (start < newline && Overlaps(new TextRange(start, newline), section))
            {
                Remove(start, newline);
            }
        }

        private void ClearFootnoteReference(FootnoteLink footnote, TextRange range)
        {
            switch (footnotes)
            {
                case FootnoteClearing.RemoveReferences:
                    Remove(range.Start, range.End);
                    break;
                case FootnoteClearing.InlineText:
                    var spaceBefore = range.Start > 0 && char.IsWhiteSpace(text[range.Start - 1]) ? "" : " ";
                    replacements.Add(new Replacement(range.Start, range.End, InlinedFootnote(footnote.Footnote, spaceBefore), 0));
                    break;
            }
        }

        // A footnote with an empty definition leaves nothing behind.
        private string InlinedFootnote(Footnote footnote, string spaceBefore)
        {
            var content = footnote.Count == 0 ? "" : text[footnote[0].Span.Start..(footnote[^1].Span.End + 1)];
            var oneLine = LineBreakWithIndentPattern().Replace(content, " ").Trim();
            return oneLine.Length == 0 ? "" : $"{spaceBefore}({oneLine})";
        }

        private string PlainText(ContainerInline container) => string.Concat(container.Select(PlainText));

        private string PlainText(Inline inline) => inline switch
        {
            HtmlInline html => html.Tag.StartsWith(HtmlComments.Open, StringComparison.Ordinal) ? Slice(inline) : "",
            CodeInline code => code.Content,
            AutolinkInline => Slice(inline)[1..^1],
            LineBreakInline => " ",
            FootnoteLink { IsBackLink: false } footnote => footnotes switch
            {
                FootnoteClearing.RemoveReferences => "",
                FootnoteClearing.InlineText => InlinedFootnote(footnote.Footnote, " "),
                _ => Slice(inline),
            },
            ContainerInline container => PlainText(container),
            _ => Slice(inline),
        };

        private string Slice(MarkdownObject node) => text[node.Span.Start..(node.Span.End + 1)];

        // Inner formatting resolves first, so outer delimiters can move past any inner ones it removes.
        private void ResolveBoundaries()
        {
            foreach (var boundary in boundaries.OrderByDescending(boundary => boundary.Depth))
            {
                var position = boundary.Anchor;
                if (boundary.IsClosing)
                {
                    while (position > boundary.Limit && IsPassable(position - 1))
                    {
                        position--;
                    }
                }
                else
                {
                    while (position < boundary.Limit && IsPassable(position))
                    {
                        position++;
                    }
                }

                var reachedOwnDelimiter = boundary.IsClosing ? position <= boundary.Limit : position >= boundary.Limit;
                if (reachedOwnDelimiter)
                {
                    Remove(boundary.FallbackRemoval.Start, boundary.FallbackRemoval.End);
                }
                else
                {
                    var order = boundary.IsClosing ? -boundary.Depth - 1 : boundary.Depth + 1;
                    replacements.Add(new Replacement(position, position, boundary.Text, order));
                }
            }
        }

        private bool IsPassable(int position) =>
            char.IsWhiteSpace(text[position]) || replacements.Any(replacement => replacement.Start <= position && position < replacement.End);

        private (string Text, Func<int, bool, int> Map) Apply(List<Replacement> ordered)
        {
            var builder = new StringBuilder();
            var applied = new List<(int Start, int End, int NewStart, int NewLength)>();
            var position = 0;
            foreach (var replacement in ordered)
            {
                var start = Math.Max(replacement.Start, position);
                if (replacement.End < start || (replacement.End == start && replacement.Start < position))
                {
                    continue;
                }

                builder.Append(text, position, start - position);
                applied.Add((start, replacement.End, builder.Length, replacement.Text.Length));
                builder.Append(replacement.Text);
                position = Math.Max(position, replacement.End);
            }

            builder.Append(text, position, text.Length - position);

            int Map(int original, bool atEnd)
            {
                var shift = 0;
                foreach (var (start, end, newStart, newLength) in applied)
                {
                    if (original < start || (original == start && !atEnd && end > start))
                    {
                        break;
                    }

                    if (original < end)
                    {
                        return atEnd ? newStart + newLength : newStart;
                    }

                    shift = newStart + newLength - end;
                }

                return original + shift;
            }

            return (builder.ToString(), Map);
        }

        private void Remove(int start, int end)
        {
            if (end > start)
            {
                replacements.Add(new Replacement(start, end, "", 0));
            }
        }

        private void RemoveLine(TextRange line)
        {
            if (line.End < text.Length)
            {
                Remove(line.Start, line.End + 1);
            }
            else
            {
                Remove(Math.Max(0, line.Start - 1), line.End);
            }
        }

        private int SkipSpaces(int position, int limit)
        {
            while (position < limit && (text[position] == ' ' || text[position] == '\t'))
            {
                position++;
            }

            return position;
        }

        private bool Touches(Block block) => Overlaps(new TextRange(block.Span.Start, block.Span.End + 1), new TextRange(TouchedRange.Start, TouchedRange.End + 1));

        private bool IsSkipped(MarkdownObject node) => skipped.Any(range => range.Start <= node.Span.Start && node.Span.Start < range.End);

        private bool IsSkipped(TextRange line) => skipped.Any(range => range.Start <= line.Start && line.Start < range.End);

        private bool Contains(Block block, TextRange line) =>
            block.Span.Start <= line.End && line.Start <= block.Span.End && block is not MarkdownDocument;

        private bool StartsOn(Block block, TextRange line) => TextLines.LineAt(text, block.Span.Start).Start == line.Start;
    }
}
