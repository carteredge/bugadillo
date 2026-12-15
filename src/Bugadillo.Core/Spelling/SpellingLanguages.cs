namespace Bugadillo.Core.Spelling;

// Code is the value stored in settings; Dictionary names the bundled Hunspell files (Dictionaries/<name>/<name>.aff
// and .dic), which are embedded in this assembly.
public sealed record SpellingLanguage(string Code, string Name, string Dictionary);

public static class SpellingLanguages
{
    public static SpellingLanguage Default { get; } = new("en-US", "English (United States)", "en_US");

    public static IReadOnlyList<SpellingLanguage> All { get; } = [Default];

    public static SpellingLanguage Find(string code) =>
        All.FirstOrDefault(language => string.Equals(language.Code, code, StringComparison.OrdinalIgnoreCase)) ?? Default;
}
