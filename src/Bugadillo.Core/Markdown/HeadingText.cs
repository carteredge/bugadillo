using System.Text.RegularExpressions;
using Markdig.Syntax;

namespace Bugadillo.Core.Markdown;

// The text a heading shows in the preview, without its # signs, setext underline, or formatting.
public static partial class HeadingText
{
    [GeneratedRegex(@"\s+#+\s*$")]
    private static partial Regex ClosingHashesPattern();

    public static string Of(string text, HeadingBlock heading)
    {
        var lines = text.Substring(heading.Span.Start, heading.Span.Length).Split('\n');
        var source = heading.IsSetext
            ? string.Join(" ", lines.Take(lines.Length - 1))
            : ClosingHashesPattern().Replace(lines[0].TrimEnd('\r'), "");
        return SortKeys.Text(source);
    }
}
