namespace Bugadillo.Core.Spelling;

// From the environment file's "Spelling" section.
public sealed class SpellingSettings
{
    public const string SectionName = "Spelling";

    // How long after typing stops the note is checked again.
    public int CheckDelayMilliseconds { get; set; } = 500;

    // The most suggestions the right-click menu shows for a misspelled word.
    public int SuggestionLimit { get; set; } = 6;
}
