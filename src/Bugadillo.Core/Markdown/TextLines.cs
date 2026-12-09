namespace Bugadillo.Core.Markdown;

// Line helpers shared by the editing commands, which act on the selection or, with none, on the current line.
public static class TextLines
{
    // A line's range, without its line break.
    public static TextRange LineAt(string text, int position)
    {
        var start = position == 0 ? 0 : text.LastIndexOf('\n', position - 1) + 1;
        var end = text.IndexOf('\n', position);
        return new TextRange(start, end < 0 ? text.Length : end);
    }

    // The current line's text without its indentation and trailing spaces, or an empty range at the cursor on a blank line.
    public static TextRange LineContentAt(string text, int position)
    {
        var line = LineAt(text, position);
        var start = line.Start;
        while (start < line.End && char.IsWhiteSpace(text[start]))
        {
            start++;
        }

        var end = line.End;
        while (end > start && char.IsWhiteSpace(text[end - 1]))
        {
            end--;
        }

        return start == end ? new TextRange(position, position) : new TextRange(start, end);
    }

    public static TextRange SelectionOrLineContent(string text, int selectionFrom, int selectionTo) =>
        selectionFrom == selectionTo ? LineContentAt(text, selectionFrom) : new TextRange(selectionFrom, selectionTo);

    // Every line the range touches. A selection that ends at the very start of a line doesn't touch that line.
    public static IReadOnlyList<TextRange> LinesTouching(string text, TextRange range)
    {
        var end = range.End > range.Start && range.End > 0 && text[range.End - 1] == '\n' ? range.End - 1 : range.End;
        var lines = new List<TextRange>();
        var line = LineAt(text, range.Start);
        while (true)
        {
            lines.Add(line);
            if (line.End >= end || line.End >= text.Length)
            {
                return lines;
            }

            line = LineAt(text, line.End + 1);
        }
    }
}
