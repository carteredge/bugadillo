namespace Bugadillo.Core.Markdown;

public static class MarkdownTables
{
    private const string EmptyCell = "     ";
    private const string DelimiterCell = " --- ";

    // Rows include the header row, so the smallest table is a header with its delimiter row.
    public static string Create(int rows, int columns)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(rows, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(columns, 1);

        var row = Row(EmptyCell, columns);
        var lines = new List<string> { row, Row(DelimiterCell, columns) };
        lines.AddRange(Enumerable.Repeat(row, rows - 1));
        return string.Join("\n", lines);
    }

    // A table must stand apart from the text around it, so it goes on a blank current line, or after the current
    // line, with a blank line on each side. The cursor lands in the first header cell.
    public static SelectionEdit Insert(string text, int position, int rows, int columns)
    {
        var table = Create(rows, columns);
        var line = TextLines.LineAt(text, position);
        var lineIsBlank = string.IsNullOrWhiteSpace(text[line.Start..line.End]);

        var replaceFrom = lineIsBlank ? line.Start : line.End;
        var before = lineIsBlank ? (line.Start > 0 && !PreviousLineIsBlank(text, line) ? "\n" : "") : "\n\n";
        var after = line.End < text.Length && !NextLineIsBlank(text, line) ? "\n" : "";

        var edit = new TextEdit(replaceFrom, line.End, before + table + after);
        var cursor = replaceFrom + before.Length + 2;
        return new SelectionEdit(edit, cursor, cursor);
    }

    private static string Row(string cell, int columns) => "|" + string.Join("|", Enumerable.Repeat(cell, columns)) + "|";

    private static bool PreviousLineIsBlank(string text, TextRange line)
    {
        var previous = TextLines.LineAt(text, line.Start - 1);
        return string.IsNullOrWhiteSpace(text[previous.Start..previous.End]);
    }

    private static bool NextLineIsBlank(string text, TextRange line)
    {
        var next = TextLines.LineAt(text, line.End + 1);
        return string.IsNullOrWhiteSpace(text[next.Start..next.End]);
    }
}
