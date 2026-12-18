using Bugadillo.Core.Markdown;
using Markdig;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace Bugadillo.Core.Files;

// Links in a note that point nowhere (docs/design.md, "Broken links"): to a file or folder that doesn't exist, or to a
// #heading the note doesn't have. Inline links, images, autolinks, and reference definitions are checked; a link that
// uses a reference is marked at its definition. Web links aren't checked, nor relative links in an untitled note.
public sealed class BrokenLinks(NoteTexts texts)
{
    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
        .UsePreciseSourceLocation()
        .UseYamlFrontMatter()
        .UsePipeTables()
        .UseFootnotes()
        .Build();

    public async Task<IReadOnlyList<TextRange>> FindAsync(string? notePath, string text)
    {
        var broken = new List<TextRange>();
        foreach (var (range, link) in Links(Markdig.Markdown.Parse(text, Pipeline)))
        {
            if (await IsBrokenAsync(notePath, text, link))
            {
                broken.Add(range);
            }
        }

        return broken.OrderBy(range => range.Start).ToList();
    }

    private async Task<bool> IsBrokenAsync(string? notePath, string text, string link)
    {
        var target = NoteLinks.Resolve(notePath, link);
        return target.Kind switch
        {
            LinkKind.Missing => true,
            LinkKind.Heading => target.Heading is { } heading && HeadingAnchors.Find(text, heading) is null,
            LinkKind.Note when target.Heading is { } heading => await texts.ReadAsync(target.Target) is { } other && HeadingAnchors.Find(other, heading) is null,
            _ => false,
        };
    }

    private static IEnumerable<(TextRange Range, string Link)> Links(MarkdownDocument document)
    {
        foreach (var node in document.Descendants())
        {
            switch (node)
            {
                case LinkInline { Reference: null, LocalLabel: LocalLabel.None, Url: { Length: > 0 } url } link:
                    yield return (new TextRange(link.Span.Start, link.Span.End + 1), url);
                    break;
                case LinkReferenceDefinition { UrlSpan: { IsEmpty: false } urlSpan, Url: { Length: > 0 } url }:
                    yield return (new TextRange(urlSpan.Start, urlSpan.End + 1), url);
                    break;
            }
        }
    }
}
