using Markdig;
using Markdig.Extensions.Yaml;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace Bugadillo.Core.Markdown;

public readonly record struct TextRange(int Start, int End)
{
    public bool Contains(int position) => position >= Start && position < End;
}

public sealed record StructureNode(MarkdownObject Node, TextRange Range);

public static class LiteralRegions
{
    private static readonly MarkdownPipeline StructurePipeline = new MarkdownPipelineBuilder()
        .UsePreciseSourceLocation()
        .UseYamlFrontMatter()
        .Build();

    public static MarkdownDocument Parse(string text) => Markdig.Markdown.Parse(text, StructurePipeline);

    public static ExpandedMarkdown ExpandMarkdownInHtml(string text) => MarkdownInHtml.Expand(text, Parse(text));

    // Every node of the note's structure, with Markdown inside `markdown` HTML blocks parsed as Markdown.
    // Ranges are positions in the original text.
    public static IReadOnlyList<StructureNode> Structure(string text)
    {
        var document = Parse(text);
        var expanded = MarkdownInHtml.Expand(text, document);
        if (!expanded.IsUnchanged)
        {
            document = Parse(expanded.Text);
        }

        return document.Descendants()
            .Select(node => new StructureNode(node, new TextRange(expanded.ToOriginal(node.Span.Start), expanded.ToOriginal(EndOf(node) + 1))))
            .ToList();
    }

    // Markdig's span for a code fence that is never closed covers only the opening line, though everything after it is code.
    private static int EndOf(MarkdownObject node)
    {
        if (node is not LeafBlock { Lines.Count: > 0 } leaf)
        {
            return node.Span.End;
        }

        return Math.Max(node.Span.End, leaf.Lines.Lines[leaf.Lines.Count - 1].Slice.End);
    }

    public static bool IsCodeOrFrontMatter(MarkdownObject node) => node is CodeBlock or CodeInline or YamlFrontMatterBlock;

    public static IReadOnlyList<TextRange> CodeAndFrontMatter(string text) =>
        Structure(text).Where(entry => IsCodeOrFrontMatter(entry.Node)).Select(entry => entry.Range).ToList();
}
