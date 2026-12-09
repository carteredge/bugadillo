using System.Net;
using System.Text.RegularExpressions;
using Markdig;
using Markdig.Extensions.EmphasisExtras;

namespace Bugadillo.Core.Markdown;

// What Sort compares: the text a line shows in the preview, not its Markdown. Markers (quotes, list bullets and
// numbers, task boxes, heading signs), formatting, link targets, footnote references, and HTML tags are left out,
// so "- [Zebra](z.md)" compares as "Zebra". Code compares as written, because it is shown as written.
public static partial class SortKeys
{
    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
        .UseAutoLinks()
        .UseEmphasisExtras(
            EmphasisExtraOptions.Strikethrough
            | EmphasisExtraOptions.Subscript
            | EmphasisExtraOptions.Superscript
            | EmphasisExtraOptions.Marked)
        .Build();

    [GeneratedRegex(@"^(?:\s*>)*\s*")]
    private static partial Regex LeadingQuotesPattern();

    [GeneratedRegex(@"^(?:[-*+]|\d{1,9}[.)])(?:\s+|$)")]
    private static partial Regex ListMarkerPattern();

    [GeneratedRegex(@"^\[[ xX]\]\s+")]
    private static partial Regex TaskMarkerPattern();

    [GeneratedRegex(@"^#{1,6}(?:\s+|$)")]
    private static partial Regex HeadingMarkerPattern();

    [GeneratedRegex(@"\[\^[^\]\s]+\]")]
    private static partial Regex FootnoteReferencePattern();

    [GeneratedRegex(@"<[^>]*>")]
    private static partial Regex HtmlTagPattern();

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespacePattern();

    [GeneratedRegex(@"(?<!\\)\|")]
    private static partial Regex CellSeparatorPattern();

    public static string Text(string line)
    {
        var content = LeadingQuotesPattern().Replace(line, "", 1);
        content = ListMarkerPattern().Replace(content, "", 1);
        content = TaskMarkerPattern().Replace(content, "", 1);
        content = HeadingMarkerPattern().Replace(content, "", 1);
        content = FootnoteReferencePattern().Replace(content, "");
        var plain = WebUtility.HtmlDecode(Markdig.Markdown.ToPlainText(content, Pipeline));
        return WhitespacePattern().Replace(HtmlTagPattern().Replace(plain, ""), " ").Trim();
    }

    // A table row compares cell by cell, by each cell's shown text.
    public static string TableRow(string line)
    {
        var cells = CellSeparatorPattern().Split(line.Trim()).ToList();
        if (cells.Count > 1 && cells[0].Length == 0)
        {
            cells.RemoveAt(0);
        }

        if (cells.Count > 1 && cells[^1].Length == 0)
        {
            cells.RemoveAt(cells.Count - 1);
        }

        return string.Join("\t", cells.Select(Text));
    }

    public static string Code(string line) => line.Trim();
}
