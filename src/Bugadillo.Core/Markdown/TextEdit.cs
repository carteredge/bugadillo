namespace Bugadillo.Core.Markdown;

public sealed record TextEdit(int From, int To, string Insert, int? Cursor = null)
{
    public static TextEdit? Between(string original, string updated, int? cursor = null)
    {
        if (original == updated)
        {
            return null;
        }

        var prefixLength = 0;
        var shorterLength = Math.Min(original.Length, updated.Length);
        while (prefixLength < shorterLength && original[prefixLength] == updated[prefixLength])
        {
            prefixLength++;
        }

        var suffixLength = 0;
        while (suffixLength < shorterLength - prefixLength
            && original[original.Length - 1 - suffixLength] == updated[updated.Length - 1 - suffixLength])
        {
            suffixLength++;
        }

        return new TextEdit(
            prefixLength,
            original.Length - suffixLength,
            updated[prefixLength..(updated.Length - suffixLength)],
            cursor);
    }

    public string ApplyTo(string text) => text[..From] + Insert + text[To..];
}
