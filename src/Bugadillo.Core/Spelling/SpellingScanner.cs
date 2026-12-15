using System.Text.RegularExpressions;
using Bugadillo.Core.Markdown;
using Markdig.Extensions.Yaml;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace Bugadillo.Core.Spelling;

// HasLeadingApostrophe: an apostrophe comes right before the word, starting it (as in 'tis) or opening a quote.
public sealed record SpellingWord(TextRange Range, string Text, bool HasLeadingApostrophe = false);

// The words in a note that spellcheck looks at. Always skipped: code, link and image targets and titles, reference
// labels and definitions, <…> autolinks, HTML tags, footnote labels, and numbers. The options skip more.
// Positions are in the note's text; Markdown inside `markdown` HTML blocks is parsed as Markdown.
public static partial class SpellingScanner
{
    [GeneratedRegex(@"[\p{L}\p{M}\p{N}]+(?:['’][\p{L}\p{M}\p{N}]+)*")]
    private static partial Regex WordPattern();

    [GeneratedRegex(@"\[\^[^\]\s]+\]")]
    private static partial Regex FootnoteLabelPattern();

    [GeneratedRegex(@"<!--[\s\S]*?(?:-->|\z)")]
    private static partial Regex CommentPattern();

    [GeneratedRegex(@"</?[A-Za-z][^<>]*>")]
    private static partial Regex TagPattern();

    [GeneratedRegex(@"\b[A-Za-z][A-Za-z0-9+.-]*://\S+|\bwww\.\S+|[\w.+-]+@[\w-]+(?:\.[\w-]+)+")]
    private static partial Regex AddressPattern();

    public static IReadOnlyList<SpellingWord> Words(string text, SpellingOptions options)
    {
        var skipped = SkippedRanges(text, options).OrderBy(range => range.Start).ToList();
        var words = new List<SpellingWord>();
        var nextSkipped = 0;
        foreach (Match match in WordPattern().Matches(text))
        {
            var end = match.Index + match.Length;
            while (nextSkipped < skipped.Count && skipped[nextSkipped].End <= match.Index)
            {
                nextSkipped++;
            }

            if (!OverlapsAny(skipped, nextSkipped, match.Index, end) && IsChecked(match.Value, options))
            {
                words.Add(new SpellingWord(new TextRange(match.Index, end), match.Value, HasLeadingApostrophe(text, match.Index)));
            }
        }

        return words;
    }

    // Ranges before `first` all end before this word (and before every later word). The rest are sorted by start,
    // so the search stops at the first one that starts after the word.
    private static bool OverlapsAny(List<TextRange> ranges, int first, int start, int end)
    {
        for (var index = first; index < ranges.Count && ranges[index].Start < end; index++)
        {
            if (ranges[index].End > start)
            {
                return true;
            }
        }

        return false;
    }

    // An apostrophe between letters is already part of the word, so one right before a word always leads it.
    private static bool HasLeadingApostrophe(string text, int wordStart) =>
        wordStart > 0 && text[wordStart - 1] is '\'' or '’';

    private static bool IsChecked(string word, SpellingOptions options)
    {
        var digits = word.Count(char.IsDigit);
        if (digits == word.Length || (options.SkipWordsWithDigits && digits > 0))
        {
            return false;
        }

        return !(options.SkipAllCaps && SpellingWords.IsAllCaps(word));
    }

    private static List<TextRange> SkippedRanges(string text, SpellingOptions options)
    {
        var ranges = new List<TextRange>();
        var document = LiteralRegions.Parse(text);
        var expanded = MarkdownInHtml.Expand(text, document);
        if (!expanded.IsUnchanged)
        {
            document = LiteralRegions.Parse(expanded.Text);
        }

        foreach (var node in document.Descendants())
        {
            ranges.AddRange(SkippedBy(node, options).Select(span => new TextRange(expanded.ToOriginal(span.Start), expanded.ToOriginal(span.End + 1))));
        }

        ranges.AddRange(Matches(FootnoteLabelPattern(), text));
        ranges.AddRange(Matches(TagPattern(), text));
        if (options.SkipComments)
        {
            ranges.AddRange(Matches(CommentPattern(), text));
        }

        if (options.SkipAddresses)
        {
            ranges.AddRange(Matches(AddressPattern(), text));
        }

        return ranges;
    }

    // Markdig's front matter block is a kind of code block, so it's matched first.
    private static IEnumerable<SourceSpan> SkippedBy(MarkdownObject node, SpellingOptions options) => node switch
    {
        YamlFrontMatterBlock => options.SkipFrontMatter ? [node.Span] : [],
        CodeBlock or CodeInline or AutolinkInline or LinkReferenceDefinition => [node.Span],
        LinkInline link => LinkParts(link),
        _ => [],
    };

    private static IEnumerable<SourceSpan> LinkParts(LinkInline link)
    {
        if (!link.UrlSpan.IsEmpty)
        {
            yield return link.UrlSpan;
        }

        if (!link.TitleSpan.IsEmpty)
        {
            yield return link.TitleSpan;
        }

        // In [text][label] the label follows the text; in [text][] Markdig's label span is the text itself.
        var textEnd = link.LastChild?.Span.End ?? link.Span.Start;
        if (!link.LabelSpan.IsEmpty && link.LabelSpan.Start > textEnd)
        {
            yield return link.LabelSpan;
        }
    }

    private static IEnumerable<TextRange> Matches(Regex pattern, string text) =>
        pattern.Matches(text).Select(match => new TextRange(match.Index, match.Index + match.Length));
}
