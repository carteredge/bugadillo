using System.Text.RegularExpressions;
using Markdig;
using Markdig.Extensions.Yaml;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace Bugadillo.Core.Markdown;

public sealed record FootnoteToken(string Label, int LabelStart, bool IsDefinition)
{
    public int Start => LabelStart - 2;

    public int End => LabelStart + Label.Length + 1;
}

public static partial class FootnoteScanner
{
    public const string CommentStart = "<!--";

    private static readonly MarkdownPipeline StructurePipeline = new MarkdownPipelineBuilder()
        .UsePreciseSourceLocation()
        .UseYamlFrontMatter()
        .Build();

    [GeneratedRegex(@"\[\^(?<label>[^\]\s]+)\]")]
    private static partial Regex FootnotePattern();

    [GeneratedRegex(@"^(<!-- *)? {0,3}\[\^[^\]\s]+\]:")]
    private static partial Regex DefinitionLinePattern();

    public static IReadOnlyList<FootnoteToken> Scan(string text, bool includeComments = false)
    {
        var ignored = IgnoredRanges(text, includeComments);
        var tokens = new List<FootnoteToken>();

        foreach (Match match in FootnotePattern().Matches(text))
        {
            if (ignored.Any(range => match.Index >= range.Start && match.Index < range.End))
            {
                continue;
            }

            var label = match.Groups["label"];
            tokens.Add(new FootnoteToken(label.Value, label.Index, IsDefinitionAt(text, match.Index, match.Length)));
        }

        return tokens;
    }

    public static bool IsDefinitionLine(string line) => DefinitionLinePattern().IsMatch(line);

    public static IReadOnlyList<(int Start, string Text)> Lines(string text)
    {
        var lines = new List<(int Start, string Text)>();
        var start = 0;
        while (true)
        {
            var newline = text.IndexOf('\n', start);
            var end = newline < 0 ? text.Length : newline;
            lines.Add((start, text[start..end].TrimEnd('\r')));
            if (newline < 0)
            {
                return lines;
            }

            start = newline + 1;
        }
    }

    private static bool IsDefinitionAt(string text, int index, int length)
    {
        var lineStart = index == 0 ? 0 : text.LastIndexOf('\n', index - 1) + 1;
        var followedByColon = index + length < text.Length && text[index + length] == ':';
        var prefix = text[lineStart..index];
        if (prefix.StartsWith(CommentStart, StringComparison.Ordinal))
        {
            prefix = prefix[CommentStart.Length..].TrimStart(' ');
        }

        return followedByColon && prefix.Length <= 3 && prefix.All(character => character == ' ');
    }

    // Footnote syntax inside code, HTML comments, or front matter is ordinary text, not a footnote.
    private static List<(int Start, int End)> IgnoredRanges(string text, bool includeComments)
    {
        var document = Markdig.Markdown.Parse(text, StructurePipeline);
        return document.Descendants()
            .Where(node => IsCodeOrFrontMatter(node) || (!includeComments && IsComment(node)))
            .Select(node => (node.Span.Start, node.Span.End + 1))
            .ToList();
    }

    private static bool IsCodeOrFrontMatter(MarkdownObject node) => node is CodeBlock or CodeInline or YamlFrontMatterBlock;

    private static bool IsComment(MarkdownObject node) => node switch
    {
        HtmlBlock block => block.Type == HtmlBlockType.Comment,
        HtmlInline inline => inline.Tag.StartsWith(CommentStart, StringComparison.Ordinal),
        _ => false,
    };
}
