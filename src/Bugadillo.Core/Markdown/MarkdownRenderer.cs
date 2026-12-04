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
        .UseAutoLinks()
        .UseEmphasisExtras(
            EmphasisExtraOptions.Strikethrough
            | EmphasisExtraOptions.Subscript
            | EmphasisExtraOptions.Superscript
            | EmphasisExtraOptions.Marked)
        .UseFootnotes()
        .UseTaskLists()
        .Use<PageBreakExtension>()
        .Build();

    private readonly HtmlSanitizer sanitizer = CreateSanitizer();

    public string RenderHtml(string markdown)
    {
        var expanded = LiteralRegions.ExpandMarkdownInHtml(markdown);
        var prepared = ReusedFootnoteLabels.Prepare(expanded.Text);
        var document = Markdig.Markdown.Parse(prepared.Text, pipeline);
        prepared.LinkExtraDefinitions(document);
        return sanitizer.Sanitize(document.ToHtml(pipeline));
    }

    private static HtmlSanitizer CreateSanitizer()
    {
        var sanitizer = new HtmlSanitizer();
        sanitizer.AllowedTags.Add("style");
        sanitizer.AllowedAttributes.Add("class");
        sanitizer.AllowedAttributes.Add("id");
        sanitizer.AllowedSchemes.Add("mailto");
        return sanitizer;
    }
}
