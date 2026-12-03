using Markdig;
using Markdig.Extensions.Yaml;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace Bugadillo.Core.Markdown;

public readonly record struct TextRange(int Start, int End)
{
    public bool Contains(int position) => position >= Start && position < End;
}

public static class LiteralRegions
{
    private static readonly MarkdownPipeline StructurePipeline = new MarkdownPipelineBuilder()
        .UsePreciseSourceLocation()
        .UseYamlFrontMatter()
        .Build();

    public static MarkdownDocument ParseStructure(string text) => Markdig.Markdown.Parse(text, StructurePipeline);

    public static bool IsCodeOrFrontMatter(MarkdownObject node) => node is CodeBlock or CodeInline or YamlFrontMatterBlock;

    public static TextRange RangeOf(MarkdownObject node) => new(node.Span.Start, node.Span.End + 1);

    public static IReadOnlyList<TextRange> CodeAndFrontMatter(string text) =>
        ParseStructure(text).Descendants().Where(IsCodeOrFrontMatter).Select(RangeOf).ToList();
}
