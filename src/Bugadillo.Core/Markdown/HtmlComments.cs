using System.Text;

namespace Bugadillo.Core.Markdown;

public static class HtmlComments
{
    public const string Open = "<!--";
    public const string Close = "-->";

    private const string PaddedOpen = Open + " ";
    private const string PaddedClose = " " + Close;
    private const string EmptyComment = PaddedOpen + PaddedClose;

    public static IReadOnlyList<TextRange> Find(string text)
    {
        var literal = LiteralRegions.CodeAndFrontMatter(text);
        var comments = new List<TextRange>();
        var position = 0;

        while ((position = text.IndexOf(Open, position, StringComparison.Ordinal)) >= 0)
        {
            if (literal.Any(range => range.Contains(position)))
            {
                position += Open.Length;
                continue;
            }

            var close = text.IndexOf(Close, position + Open.Length, StringComparison.Ordinal);
            var end = close < 0 ? text.Length : close + Close.Length;
            comments.Add(new TextRange(position, end));
            position = end;
        }

        return comments;
    }

    public static SelectionEdit Toggle(string text, int selectionFrom, int selectionTo) =>
        Uncomment(text, selectionFrom, selectionTo) ?? Comment(text, selectionFrom, selectionTo)!;

    // Null when the section is already entirely inside one comment.
    public static SelectionEdit? Comment(string text, int selectionFrom, int selectionTo)
    {
        var section = TextLines.SelectionOrLineContent(text, selectionFrom, selectionTo);
        var comments = Find(text);
        if (Enclosing(comments, section) is not null)
        {
            return null;
        }

        if (section.Start == section.End)
        {
            var insertion = new TextEdit(section.Start, section.Start, EmptyComment);
            var cursor = section.Start + PaddedOpen.Length;
            return new SelectionEdit(insertion, cursor, cursor);
        }

        return CommentSection(text, ExtendOverPartialComments(section, comments), comments, selectionFrom, selectionTo);
    }

    // Null unless the section is entirely inside one comment.
    public static SelectionEdit? Uncomment(string text, int selectionFrom, int selectionTo)
    {
        var section = TextLines.SelectionOrLineContent(text, selectionFrom, selectionTo);
        var enclosing = Enclosing(Find(text), section);
        return enclosing is { } comment ? UncommentSection(text, comment, section, selectionFrom, selectionTo) : null;
    }

    private static TextRange? Enclosing(IReadOnlyList<TextRange> comments, TextRange section) =>
        comments.Where(comment => comment.Start <= section.Start && section.End <= comment.End).Select(comment => (TextRange?)comment).FirstOrDefault();

    private static SelectionEdit UncommentSection(string text, TextRange comment, TextRange section, int selectionFrom, int selectionTo)
    {
        var content = ContentOf(text, comment);
        var uncommented = section.Start == section.End ? content : ClampTo(section, content);

        var before = CommentBefore(text, comment, content, uncommented);
        var after = CommentAfter(text, comment, content, uncommented);
        var edit = new TextEdit(comment.Start, comment.End, before + text[uncommented.Start..uncommented.End] + after);

        int Map(int position) => comment.Start + before.Length + Math.Clamp(position, uncommented.Start, uncommented.End) - uncommented.Start;
        return new SelectionEdit(edit, Map(selectionFrom), Map(selectionTo));
    }

    private static TextRange ClampTo(TextRange range, TextRange bounds)
    {
        var start = Math.Clamp(range.Start, bounds.Start, bounds.End);
        return new TextRange(start, Math.Clamp(range.End, start, bounds.End));
    }

    // The part of the comment before the uncommented text stays a comment, with whitespace next to the uncommented text moved outside it.
    private static string CommentBefore(string text, TextRange comment, TextRange content, TextRange uncommented)
    {
        var remainder = text[content.Start..uncommented.Start];
        var remainderText = remainder.TrimEnd();
        if (remainderText.Length == 0)
        {
            return remainder;
        }

        return text[comment.Start..content.Start] + remainderText + PaddedClose + remainder[remainderText.Length..];
    }

    private static string CommentAfter(string text, TextRange comment, TextRange content, TextRange uncommented)
    {
        var remainder = text[uncommented.End..content.End];
        var remainderText = remainder.TrimStart();
        if (remainderText.Length == 0)
        {
            return remainder;
        }

        return remainder[..^remainderText.Length] + PaddedOpen + remainderText + text[content.End..comment.End];
    }

    private static SelectionEdit CommentSection(string text, TextRange section, IReadOnlyList<TextRange> comments, int selectionFrom, int selectionTo)
    {
        var removedDelimiters = comments
            .Where(comment => section.Start <= comment.Start && comment.End <= section.End)
            .SelectMany(comment => Delimiters(text, comment))
            .ToList();

        var inner = new StringBuilder(text[section.Start..section.End]);
        foreach (var delimiter in removedDelimiters.OrderByDescending(delimiter => delimiter.Start))
        {
            inner.Remove(delimiter.Start - section.Start, delimiter.End - delimiter.Start);
        }

        var edit = new TextEdit(section.Start, section.End, PaddedOpen + inner.ToString() + PaddedClose);

        int Map(int position)
        {
            var clamped = Math.Clamp(position, section.Start, section.End);
            var removedBefore = removedDelimiters.Sum(delimiter => Math.Max(0, Math.Min(clamped, delimiter.End) - delimiter.Start));
            return clamped - removedBefore + PaddedOpen.Length;
        }

        return new SelectionEdit(edit, Map(selectionFrom), Map(selectionTo));
    }

    // HTML comments can't nest, so a comment that straddles the section's edge is taken in whole.
    private static TextRange ExtendOverPartialComments(TextRange section, IReadOnlyList<TextRange> comments)
    {
        var start = section.Start;
        var end = section.End;
        foreach (var comment in comments)
        {
            if (comment.Start < start && start < comment.End)
            {
                start = comment.Start;
            }

            if (comment.Start < end && end < comment.End)
            {
                end = comment.End;
            }
        }

        return new TextRange(start, end);
    }

    private static TextRange ContentOf(string text, TextRange comment)
    {
        var isClosed = comment.End - comment.Start >= Open.Length + Close.Length
            && text.AsSpan(comment.End - Close.Length, Close.Length).SequenceEqual(Close);
        var start = comment.Start + Open.Length;
        var end = isClosed ? comment.End - Close.Length : comment.End;

        if (start < end && text[start] == ' ')
        {
            start++;
        }

        if (start < end && text[end - 1] == ' ')
        {
            end--;
        }

        return new TextRange(start, end);
    }

    private static IEnumerable<TextRange> Delimiters(string text, TextRange comment)
    {
        var content = ContentOf(text, comment);
        yield return new TextRange(comment.Start, content.Start);
        if (content.End < comment.End)
        {
            yield return new TextRange(content.End, comment.End);
        }
    }
}
