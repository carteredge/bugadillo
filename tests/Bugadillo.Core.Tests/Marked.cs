namespace Bugadillo.Core.Tests;

// Selections written into test text: « and » mark a selection, and | marks a cursor.
public static class Marked
{
    private const char SelectionStart = '«';
    private const char SelectionEnd = '»';
    private const char Cursor = '|';

    public static (string Text, int From, int To) Unmark(string marked)
    {
        var cursor = marked.IndexOf(Cursor);
        if (cursor >= 0)
        {
            return (marked.Remove(cursor, 1), cursor, cursor);
        }

        var from = marked.IndexOf(SelectionStart);
        var to = marked.IndexOf(SelectionEnd) - 1;
        return (marked.Remove(from, 1).Remove(to, 1), from, to);
    }

    public static string Mark(string text, int from, int to) =>
        from == to
            ? text.Insert(from, Cursor.ToString())
            : text.Insert(to, SelectionEnd.ToString()).Insert(from, SelectionStart.ToString());
}
