namespace Bugadillo.Core.Spelling;

// What the checker skips besides what it always skips (code, link and image targets, <…> autolinks, HTML tags, and
// footnote labels). Set by the spellcheck settings.
public sealed record SpellingOptions(
    SpellingLanguage Language,
    bool SkipWordsWithDigits = true,
    bool SkipAllCaps = false,
    bool SkipComments = false,
    bool SkipFrontMatter = false,
    bool SkipAddresses = false)
{
    public static SpellingOptions Default { get; } = new(SpellingLanguages.Default);
}
