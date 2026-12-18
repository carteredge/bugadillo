using Markdig;
using Markdig.Extensions.AutoIdentifiers;
using Markdig.Renderers.Html;
using Markdig.Syntax;

namespace Bugadillo.Core.Markdown;

// Where "#some-heading" in a link points in the note's text. Headings get the same identifiers the preview gives
// them (GitHub's rule: lowercase, punctuation removed, spaces as hyphens, "-1" and so on for repeats).
public sealed record HeadingAnchor(int Position, string Id, string Text);

public static class HeadingAnchors
{
    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
        .UsePreciseSourceLocation()
        .UseYamlFrontMatter()
        .UseAutoIdentifiers(AutoIdentifierOptions.GitHub)
        .Build();

    public static HeadingAnchor? Find(string markdown, string heading) =>
        All(markdown).FirstOrDefault(anchor => string.Equals(anchor.Id, heading, StringComparison.OrdinalIgnoreCase));

    public static IReadOnlyList<HeadingAnchor> All(string markdown) =>
        Markdig.Markdown.Parse(markdown, Pipeline).Descendants<HeadingBlock>()
            .Select(block => new HeadingAnchor(block.Span.Start, block.GetAttributes().Id ?? "", HeadingText.Of(markdown, block)))
            .ToList();
}
