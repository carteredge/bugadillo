using Bugadillo.Core.Files;
using Ganss.Xss;
using Markdig;
using Markdig.Extensions.AutoIdentifiers;
using Markdig.Extensions.EmphasisExtras;

namespace Bugadillo.Core.Markdown;

public sealed class MarkdownRenderer
{
    private readonly MarkdownPipeline pipeline = new MarkdownPipelineBuilder()
        .UseYamlFrontMatter()
        .UsePipeTables()
        .UseAutoIdentifiers(AutoIdentifierOptions.GitHub)
        .UseEmphasisExtras(
            EmphasisExtraOptions.Strikethrough
            | EmphasisExtraOptions.Subscript
            | EmphasisExtraOptions.Superscript
            | EmphasisExtraOptions.Marked)
        .UseFootnotes()
        .UseTaskLists()
        .Use<PageBreakExtension>()
        .Build();

    // Relative links and images are relative to the note's folder; without a path (an untitled note) they stay as
    // written. Links aren't followed by the page: the preview passes clicks to LinkFollower.
    public string RenderHtml(string markdown, string? notePath = null)
    {
        var expanded = LiteralRegions.ExpandMarkdownInHtml(markdown);
        var prepared = ReusedFootnoteLabels.Prepare(expanded.Text);
        var document = Markdig.Markdown.Parse(prepared.Text, pipeline);
        prepared.LinkExtraDefinitions(document);
        return CreateSanitizer(notePath).Sanitize(document.ToHtml(pipeline));
    }

    private static HtmlSanitizer CreateSanitizer(string? notePath)
    {
        var sanitizer = new HtmlSanitizer();
        sanitizer.AllowedTags.Add("style");
        sanitizer.AllowedAttributes.Add("class");
        sanitizer.AllowedAttributes.Add("id");
        sanitizer.AllowedSchemes.Add("mailto");
        sanitizer.AllowedSchemes.Add("file");
        sanitizer.FilterUrl += (_, url) =>
        {
            if (url.Tag.NodeName == "IMG" && url.SanitizedUrl is not null && LocalImages.AddressFor(notePath, url.OriginalUrl) is { } address)
            {
                url.SanitizedUrl = address;
            }
        };
        return sanitizer;
    }
}
