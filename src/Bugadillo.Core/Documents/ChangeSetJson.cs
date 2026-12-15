using System.Text;
using System.Text.Json;

namespace Bugadillo.Core.Documents;

// CodeMirror's ChangeSet.toJSON format, as the editors send it. Each item covers the next part of the old text: a
// number keeps that many characters, [n] deletes n, and [n, "line", ...] replaces n characters with the lines
// joined by "\n". Lengths count UTF-16 code units, as .NET strings do.
public static class ChangeSetJson
{
    public static string Apply(string text, JsonElement changes)
    {
        var result = new StringBuilder(text.Length);
        var position = 0;
        foreach (var item in changes.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.Number)
            {
                var kept = item.GetInt32();
                result.Append(text, position, kept);
                position += kept;
                continue;
            }

            position += item[0].GetInt32();
            result.Append(string.Join('\n', item.EnumerateArray().Skip(1).Select(line => line.GetString())));
        }

        if (position != text.Length)
        {
            throw new ArgumentException($"The changes cover {position} characters, but the text has {text.Length}.", nameof(changes));
        }

        return result.ToString();
    }

    // Replaces the whole of a text of the given length.
    public static JsonElement ReplaceAll(int length, string text) =>
        JsonSerializer.SerializeToElement(new object[] { new object[] { length }.Concat(text.Split('\n')).ToArray() });
}
