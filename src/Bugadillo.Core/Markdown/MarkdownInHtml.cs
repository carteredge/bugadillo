using System.Text;
using System.Text.RegularExpressions;
using Markdig.Syntax;

namespace Bugadillo.Core.Markdown;

public sealed record TextReplacement(int Start, int RemovedLength, string Inserted);

public sealed class ExpandedMarkdown(string text, IReadOnlyList<TextReplacement> replacements)
{
    public string Text { get; } = text;

    public bool IsUnchanged => replacements.Count == 0;

    public int ToOriginal(int position)
    {
        var shift = 0;
        foreach (var replacement in replacements)
        {
            var expandedStart = replacement.Start + shift;
            if (position <= expandedStart)
            {
                break;
            }

            if (position < expandedStart + replacement.Inserted.Length)
            {
                return replacement.Start;
            }

            shift += replacement.Inserted.Length - replacement.RemovedLength;
        }

        return position - shift;
    }
}

// Content of an HTML block is raw HTML, as in CommonMark, unless its opening tag has a `markdown` attribute.
// Such a block is rewritten into CommonMark's own form for Markdown inside HTML: the tags on lines of their own,
// separated from the content by blank lines. The attribute itself is removed.
public static partial class MarkdownInHtml
{
    private const string BlankLine = "\n\n";

    private static readonly HashSet<string> RawContentTags = new(StringComparer.OrdinalIgnoreCase) { "pre", "script", "style", "textarea" };

    [GeneratedRegex("""^ {0,3}<(?<name>[A-Za-z][A-Za-z0-9-]*)(?<attributes>(?:\s+[^\s"'=<>/]+(?:\s*=\s*(?:"[^"]*"|'[^']*'|[^\s"'=<>`]+))?)*)\s*>""")]
    private static partial Regex OpeningTagPattern();

    [GeneratedRegex("""\s+markdown(?:\s*=\s*(?:"[^"]*"|'[^']*'|[^\s"'=<>`]+))?(?=[\s>])""", RegexOptions.IgnoreCase)]
    private static partial Regex MarkdownAttributePattern();

    public static ExpandedMarkdown Expand(string text, MarkdownDocument document)
    {
        var replacements = document
            .OfType<HtmlBlock>()
            .SelectMany(block => ReplacementsFor(text, block))
            .OrderBy(replacement => replacement.Start)
            .ToList();

        if (replacements.Count == 0)
        {
            return new ExpandedMarkdown(text, replacements);
        }

        var builder = new StringBuilder(text);
        foreach (var replacement in Enumerable.Reverse(replacements))
        {
            builder.Remove(replacement.Start, replacement.RemovedLength).Insert(replacement.Start, replacement.Inserted);
        }

        return new ExpandedMarkdown(builder.ToString(), replacements);
    }

    private static IEnumerable<TextReplacement> ReplacementsFor(string text, HtmlBlock block)
    {
        if (block.Type is not (HtmlBlockType.InterruptingBlock or HtmlBlockType.NonInterruptingBlock))
        {
            return [];
        }

        var blockText = text[block.Span.Start..(block.Span.End + 1)];
        var openingTag = OpeningTagPattern().Match(blockText);
        if (!openingTag.Success || RawContentTags.Contains(openingTag.Groups["name"].Value))
        {
            return [];
        }

        var attributes = openingTag.Groups["attributes"];
        var markdownAttribute = MarkdownAttributePattern().Match(attributes.Value + ">");
        if (!markdownAttribute.Success)
        {
            return [];
        }

        var replacements = new List<TextReplacement>
        {
            new(block.Span.Start + attributes.Index + markdownAttribute.Index, markdownAttribute.Length, ""),
            new(block.Span.Start + openingTag.Index + openingTag.Length, 0, BlankLine),
        };

        var closingTagStart = ClosingTagAtEnd(blockText, openingTag.Groups["name"].Value);
        if (closingTagStart > openingTag.Index + openingTag.Length)
        {
            replacements.Add(new TextReplacement(block.Span.Start + closingTagStart, 0, BlankLine));
        }

        return replacements;
    }

    private static int ClosingTagAtEnd(string blockText, string tagName)
    {
        var trimmed = blockText.TrimEnd();
        var closingTag = Regex.Match(trimmed, $@"</{Regex.Escape(tagName)}\s*>$", RegexOptions.IgnoreCase);
        return closingTag.Success ? closingTag.Index : -1;
    }
}
