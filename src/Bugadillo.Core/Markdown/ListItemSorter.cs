using System.Text.RegularExpressions;

namespace Bugadillo.Core.Markdown;

// Sorts the items of a list, given as lines. Lines indented further than the least indented ones belong to the
// item above them, so items keep their nested children; so do blank lines inside an item, and lazy continuation
// lines (unindented text right after an item's text). Nested items are sorted within their parent, down to
// `levels` levels (1 sorts only the top level), or every level when it is null. Only list items move: any other
// line, such as a paragraph inside an item after a blank line, stays in place and splits the items around it
// into separately sorted runs. Other blank lines stay where they are.
internal static partial class ListItemSorter
{
    [GeneratedRegex(@"^\s*(?:>\s?)+")]
    private static partial Regex QuotePrefixPattern();

    [GeneratedRegex(@"^(?:\s*>)*\s*")]
    private static partial Regex LeadingQuotesPattern();

    [GeneratedRegex(@"^(?:[-*+]|\d{1,9}[.)])(?:\s+|$)")]
    private static partial Regex ListMarkerPattern();

    [GeneratedRegex(@"^(?<indent>\s*)(?<number>\d{1,9})(?<delimiter>[.)])(?=\s|$)")]
    private static partial Regex OrderedItemPattern();

    private sealed record Entry(bool IsUnit, List<string> Lines);

    public static List<string> Sort(IReadOnlyList<string> lines, bool descending, int? levels) =>
        SortLines(lines, descending, levels, depth: 0);

    // How many levels Sort could sort: a level counts only when it holds list items.
    public static int LevelCount(IReadOnlyList<string> lines) => CountLevels(lines);

    public static bool IsListItem(string line) => ListMarkerPattern().IsMatch(LeadingQuotesPattern().Replace(line, "", 1));

    private static bool SortsLevel(int? levels, int depth) => levels is null || depth < levels;

    private static List<string> SortLines(IReadOnlyList<string> lines, bool descending, int? levels, int depth)
    {
        var first = lines.TakeWhile(IsBlank).Count();
        if (first == lines.Count)
        {
            return [.. lines];
        }

        var last = lines.Count - 1 - lines.Reverse().TakeWhile(IsBlank).Count();
        var entries = Entries(lines.Skip(first).Take(last - first + 1).ToList());
        if (SortsLevel(levels, depth + 1))
        {
            entries = entries.Select(entry => entry.IsUnit ? entry with { Lines = WithSortedChildren(entry.Lines, descending, levels, depth + 1) } : entry).ToList();
        }

        var sorted = SortUnits(entries, descending);
        return [.. lines.Take(first), .. sorted.SelectMany(entry => entry.Lines), .. lines.Skip(last + 1)];
    }

    private static List<string> WithSortedChildren(List<string> unit, bool descending, int? levels, int depth) =>
        unit.Count == 1 ? unit : [unit[0], .. SortLines(unit.Skip(1).ToList(), descending, levels, depth)];

    private static List<Entry> Entries(List<string> lines)
    {
        var baseIndent = lines.Where(line => !IsBlank(line)).Min(Indentation);
        var entries = new List<Entry>();
        for (var index = 0; index < lines.Count; index++)
        {
            var line = lines[index];
            var current = entries.Count > 0 && entries[^1].IsUnit ? entries[^1].Lines : null;
            if (current is not null && BelongsToCurrent(lines, index, baseIndent))
            {
                current.Add(line);
            }
            else
            {
                entries.Add(new Entry(!IsBlank(line), [line]));
            }
        }

        return entries;
    }

    private static bool BelongsToCurrent(List<string> lines, int index, int baseIndent)
    {
        var line = lines[index];
        if (IsBlank(line))
        {
            var next = lines.FindIndex(index + 1, candidate => !IsBlank(candidate));
            return next >= 0 && Indentation(lines[next]) > baseIndent;
        }

        var isLazyContinuation = !IsListItem(line) && !IsBlank(lines[index - 1]);
        return Indentation(line) > baseIndent || isLazyContinuation;
    }

    private static List<Entry> SortUnits(List<Entry> entries, bool descending)
    {
        var result = entries.ToList();
        var run = new List<int>();
        for (var index = 0; index < entries.Count; index++)
        {
            if (!entries[index].IsUnit)
            {
                continue;
            }

            if (!IsListItem(entries[index].Lines[0]))
            {
                SortRun(result, run, descending);
                run.Clear();
                continue;
            }

            run.Add(index);
        }

        SortRun(result, run, descending);
        return result;
    }

    private static void SortRun(List<Entry> entries, List<int> run, bool descending)
    {
        var units = run.Select(index => entries[index].Lines).ToList();
        var ordered = NaturalComparer.Sort(units, unit => SortKeys.Text(unit[0]), descending);
        ordered = Renumbered(units, ordered);
        for (var position = 0; position < run.Count; position++)
        {
            entries[run[position]] = new Entry(true, ordered[position]);
        }
    }

    // When every item is numbered, the numbers stay in their places and the items move between them.
    private static List<List<string>> Renumbered(List<List<string>> original, List<List<string>> ordered)
    {
        var numbers = original.Select(unit => OrderedItemPattern().Match(unit[0])).ToList();
        if (numbers.Any(match => !match.Success))
        {
            return ordered;
        }

        return ordered.Select((unit, idx) =>
        {
            var number = numbers[idx].Groups["number"].Value;
            var firstLine = OrderedItemPattern().Replace(unit[0], match => match.Groups["indent"].Value + number + match.Groups["delimiter"].Value, 1);
            return unit.Skip(1).Prepend(firstLine).ToList();
        }).ToList();
    }

    private static int CountLevels(IReadOnlyList<string> lines)
    {
        if (lines.All(IsBlank))
        {
            return 0;
        }

        var units = Entries(lines.ToList()).Where(entry => entry.IsUnit && IsListItem(entry.Lines[0])).ToList();
        return units.Count == 0 ? 0 : 1 + units.Max(unit => CountLevels(unit.Lines.Skip(1).ToList()));
    }

    // Measured after any quote markers, so a list nested inside a quote keeps its levels.
    private static int Indentation(string line) =>
        QuotePrefixPattern().Replace(line, "", 1).TakeWhile(char.IsWhiteSpace).Sum(character => character == '\t' ? 4 : 1);

    private static bool IsBlank(string line) => string.IsNullOrWhiteSpace(line);
}
