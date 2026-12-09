namespace Bugadillo.Core.Markdown;

// Compares text ignoring case, with runs of digits compared by value, so "item 2" sorts before "item 10".
public sealed class NaturalComparer : IComparer<string>
{
    public static NaturalComparer Instance { get; } = new();

    // A stable sort: items with equal keys keep their order.
    public static List<T> Sort<T>(IEnumerable<T> items, Func<T, string> key, bool descending) =>
        (descending ? items.OrderByDescending(key, Instance) : items.OrderBy(key, Instance)).ToList();

    public int Compare(string? x, string? y)
    {
        if (x is null || y is null)
        {
            return x is null ? (y is null ? 0 : -1) : 1;
        }

        var xIndex = 0;
        var yIndex = 0;
        while (xIndex < x.Length && yIndex < y.Length)
        {
            var result = char.IsAsciiDigit(x[xIndex]) && char.IsAsciiDigit(y[yIndex])
                ? CompareNumbers(x, ref xIndex, y, ref yIndex)
                : char.ToLowerInvariant(x[xIndex++]).CompareTo(char.ToLowerInvariant(y[yIndex++]));

            if (result != 0)
            {
                return result;
            }
        }

        return (x.Length - xIndex).CompareTo(y.Length - yIndex);
    }

    private static int CompareNumbers(string x, ref int xIndex, string y, ref int yIndex)
    {
        var xDigits = ReadDigits(x, ref xIndex).TrimStart('0');
        var yDigits = ReadDigits(y, ref yIndex).TrimStart('0');
        var byLength = xDigits.Length.CompareTo(yDigits.Length);
        return byLength != 0 ? byLength : string.CompareOrdinal(xDigits, yDigits);
    }

    private static string ReadDigits(string text, ref int index)
    {
        var start = index;
        while (index < text.Length && char.IsAsciiDigit(text[index]))
        {
            index++;
        }

        return text[start..index];
    }
}
