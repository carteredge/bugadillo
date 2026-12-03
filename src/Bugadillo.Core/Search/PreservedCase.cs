namespace Bugadillo.Core.Search;

public static class PreservedCase
{
    public static string Apply(string matched, string replacement)
    {
        var letters = matched.Where(char.IsLetter).ToList();
        if (letters.Count == 0 || replacement.Length == 0)
        {
            return replacement;
        }

        if (letters.Count > 1 && letters.All(char.IsUpper))
        {
            return replacement.ToUpperInvariant();
        }

        if (letters.All(char.IsLower))
        {
            return replacement.ToLowerInvariant();
        }

        if (char.IsUpper(letters[0]) && letters.Skip(1).All(char.IsLower))
        {
            return Capitalize(replacement);
        }

        return replacement;
    }

    public static IReadOnlyList<string> Apply(IReadOnlyList<string> matches, IReadOnlyList<string> replacements)
    {
        if (matches.Count != replacements.Count)
        {
            throw new ArgumentException("Each match needs exactly one replacement.", nameof(replacements));
        }

        return matches.Select((matched, idx) => Apply(matched, replacements[idx])).ToList();
    }

    private static string Capitalize(string text)
    {
        var firstLetter = text.ToList().FindIndex(char.IsLetter);
        if (firstLetter < 0)
        {
            return text;
        }

        return text[..firstLetter] + char.ToUpperInvariant(text[firstLetter]) + text[(firstLetter + 1)..];
    }
}
