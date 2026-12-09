namespace Bugadillo.Core.Markdown;

public static class Blockquotes
{
    private const string Marker = "> ";
    private const string BlankLineMarker = ">";

    // Quotes every line the selection touches, or the current line. Lines already quoted gain another level.
    // Blank lines among several get only ">", so the quote continues through them without trailing spaces.
    public static SelectionEdit Add(string text, int selectionFrom, int selectionTo)
    {
        var lines = TextLines.LinesTouching(text, new TextRange(selectionFrom, selectionTo));
        var markers = lines
            .Select(line => lines.Count > 1 && string.IsNullOrWhiteSpace(text[line.Start..line.End]) ? BlankLineMarker : Marker)
            .ToList();

        var quoted = string.Join("\n", lines.Select((line, idx) => markers[idx] + text[line.Start..line.End]));
        var edit = new TextEdit(lines[0].Start, lines[^1].End, quoted);

        int Map(int position)
        {
            var lineIndex = lines.Count(line => line.Start <= position) - 1;
            return position + markers.Take(lineIndex + 1).Sum(marker => marker.Length);
        }

        return new SelectionEdit(edit, Map(selectionFrom), Map(selectionTo));
    }
}
