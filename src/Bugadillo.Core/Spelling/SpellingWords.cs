namespace Bugadillo.Core.Spelling;

public static class SpellingWords
{
    // Typographic apostrophes are compared as straight ones, so "can’t" and "can't" are the same word.
    public static string Normalize(string word) => word.Replace('’', '\'');

    // Lowercases the first letter, which comes after the apostrophe in a word such as 'Tis.
    public static string Uncapitalize(string word)
    {
        var first = word.TakeWhile(character => !char.IsLetter(character)).Count();
        return first >= word.Length ? word : word[..first] + char.ToLowerInvariant(word[first]) + word[(first + 1)..];
    }

    public static bool IsAllCaps(string word) =>
        word.Count(char.IsLetter) >= 2 && word.Where(char.IsLetter).All(char.IsUpper);
}
