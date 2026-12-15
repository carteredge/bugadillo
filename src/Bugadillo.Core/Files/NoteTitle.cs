using System.Text.RegularExpressions;
using Bugadillo.Core.Markdown;
using Markdig;
using Markdig.Syntax;

namespace Bugadillo.Core.Files;

// A note's title is its first heading at or above the lowest title level, as the preview shows it, otherwise its
// file name without the extension.
public static partial class NoteTitle
{
    public const string Untitled = "Untitled";
    public const int HighestHeadingLevel = 1;
    public const int LowestHeadingLevel = 6;

    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
        .UsePreciseSourceLocation()
        .UseYamlFrontMatter()
        .Build();

    [GeneratedRegex(@"\s+#+\s*$")]
    private static partial Regex ClosingHashesPattern();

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
        if (heading is null)
        {
            return null;
        }

        var lines = text.Substring(heading.Span.Start, heading.Span.Length).Split('\n');
        var source = heading.IsSetext
            ? string.Join(" ", lines.Take(lines.Length - 1))
            : ClosingHashesPattern().Replace(lines[0], "");
        return SortKeys.Text(source);
    }
}
