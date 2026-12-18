using Bugadillo.Core.Markdown;
using Markdig;
using Markdig.Syntax;

namespace Bugadillo.Core.Files;

// A note's title is its first heading at or above the lowest title level, as the preview shows it, otherwise its
// file name without the extension.
public static class NoteTitle
{
    public const string Untitled = "Untitled";
    public const int HighestHeadingLevel = 1;
    public const int LowestHeadingLevel = 6;

    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
        .UsePreciseSourceLocation()
        .UseYamlFrontMatter()
        .Build();

    public static string For(string text, string? path, int lowestTitleLevel)
    {
        var heading = FirstHeadingText(text, lowestTitleLevel);
        if (!string.IsNullOrEmpty(heading))
        {
            return heading;
        }

        return path is null ? Untitled : Path.GetFileNameWithoutExtension(path);
    }

    private static string? FirstHeadingText(string text, int lowestTitleLevel)
    {
        var heading = Markdig.Markdown.Parse(text, Pipeline).Descendants<HeadingBlock>().FirstOrDefault(block => block.Level <= lowestTitleLevel);
        return heading is null ? null : HeadingText.Of(text, heading);
    }
}
