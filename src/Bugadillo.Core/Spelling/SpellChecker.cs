using Bugadillo.Core.Dialogs;
using Bugadillo.Core.Documents;
using Bugadillo.Core.Markdown;
using Bugadillo.Core.Projects;
using Bugadillo.Core.Settings;
using Microsoft.Extensions.Logging;
using WeCantSpell.Hunspell;

namespace Bugadillo.Core.Spelling;

// WithApostrophe: the word with the leading apostrophe before it (as in 'tis), when there is one.
public sealed record Misspelling(TextRange Range, string Word, IReadOnlyList<string> Suggestions, string? WithApostrophe = null);

// Checks the open note's spelling with the bundled Hunspell dictionary for its language. A word also counts as
// correct if it's in the program's word list (dictionary.txt in the user data folder), the project's word list
// (.bdproj/dictionary.txt in the note's project), or was ignored with Ignore All since the app started. The note's
// own front-matter setting turns spellcheck on or off over the project and program settings. A word after a leading
// apostrophe is correct with or without it, since the apostrophe may be part of the word ('tis) or open a quote.
public sealed class SpellChecker
{
    public const string WordListFileName = "dictionary.txt";

    private readonly DialogService dialogs;
    private readonly SpellingSettings settings;
    private readonly ILogger<SpellChecker> logger;
    private readonly WordListFile programWords;
    private readonly Dictionary<string, Task<WordList?>> dictionaries = [];
    private readonly Dictionary<(string Language, string Word), bool> dictionaryAnswers = [];
    private readonly HashSet<string> ignored = new(StringComparer.Ordinal);
    private WordListFile? projectWords;

    public SpellChecker(UserData userData, DialogService dialogs, SpellingSettings settings, ILogger<SpellChecker> logger)
    {
        this.dialogs = dialogs;
        this.settings = settings;
        this.logger = logger;
        programWords = new WordListFile(Path.Combine(userData.Folder, WordListFileName));
    }

    // A word was added or ignored, so the note should be checked again.
    public event Action? WordsChanged;

    public static bool CanAddToProject(NoteDocument note) => note.ProjectRoot is not null;

    // A file edited as plain text is never checked.
    public static bool IsEnabled(NoteDocument note, string text) => !note.IsPlainText && (NoteSpellcheckSetting.Read(text) ?? note.Settings.Spellcheck);

    public async Task<IReadOnlyList<TextRange>> MisspellingsAsync(NoteDocument note, string text)
    {
        if (!IsEnabled(note, text) || await DictionaryAsync(note) is not { } dictionary)
        {
            return [];
        }

        return SpellingScanner.Words(text, note.Settings.Spelling)
            .Where(word => !IsCorrect(note, dictionary, word))
            .Select(word => word.Range)
            .ToList();
    }

    // The misspelled word at a position (its ends included), with suggestions, or null.
    public async Task<Misspelling?> AtAsync(NoteDocument note, string text, int position)
    {
        if (!IsEnabled(note, text) || await DictionaryAsync(note) is not { } dictionary)
        {
            return null;
        }

        var word = SpellingScanner.Words(text, note.Settings.Spelling)
            .FirstOrDefault(candidate => candidate.Range.Start <= position && position <= candidate.Range.End);
        if (word is null || IsCorrect(note, dictionary, word))
        {
            return null;
        }

        var suggestions = dictionary.Suggest(SpellingWords.Normalize(word.Text)).Take(settings.SuggestionLimit).ToList();
        return new Misspelling(word.Range, word.Text, suggestions, word.HasLeadingApostrophe ? WithApostrophe(word.Text) : null);
    }

    public Task AddToProgramWordsAsync(Misspelling misspelling) => AddAsync(programWords, misspelling, "Add to Dictionary");

    public Task AddToProjectWordsAsync(NoteDocument note, Misspelling misspelling) =>
        ProjectWords(note) is { } list ? AddAsync(list, misspelling, "Add to Project Dictionary") : Task.CompletedTask;

    public void IgnoreAll(string word)
    {
        ignored.Add(SpellingWords.Normalize(word));
        WordsChanged?.Invoke();
    }

    private static string WithApostrophe(string word) => "'" + word;

    private bool IsCorrect(NoteDocument note, WordList dictionary, SpellingWord word) =>
        IsCorrect(note, dictionary, word.Text) || (word.HasLeadingApostrophe && IsCorrect(note, dictionary, WithApostrophe(word.Text)));

    private bool IsCorrect(NoteDocument note, WordList dictionary, string word)
    {
        var normalized = SpellingWords.Normalize(word);
        return ignored.Contains(normalized) || InWordList(programWords, word) || InWordList(ProjectWords(note), word) || InDictionary(note, dictionary, normalized);
    }

    private bool InDictionary(NoteDocument note, WordList dictionary, string word)
    {
        var key = (note.Settings.Spelling.Language.Code, word);
        if (!dictionaryAnswers.TryGetValue(key, out var isCorrect))
        {
            isCorrect = dictionary.Check(word);
            dictionaryAnswers[key] = isCorrect;
        }

        return isCorrect;
    }

    private bool InWordList(WordListFile? list, string word)
    {
        if (list is null)
        {
            return false;
        }

        try
        {
            return list.Contains(word);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(exception, "Couldn't read the word list {Path}.", list.Path);
            return false;
        }
    }

    private WordListFile? ProjectWords(NoteDocument note)
    {
        if (note.ProjectRoot is not { } root)
        {
            return null;
        }

        var path = Path.Combine(ProjectFile.DataFolderIn(root), WordListFileName);
        if (projectWords?.Path != path)
        {
            projectWords = new WordListFile(path);
        }

        return projectWords;
    }

    // A word after a leading apostrophe could be either form, so the user picks one.
    private async Task AddAsync(WordListFile list, Misspelling misspelling, string title)
    {
        var word = misspelling.WithApostrophe is { } withApostrophe
            ? SpellingDialogs.ToChosenWord(await dialogs.ShowAsync(SpellingDialogs.ChooseApostrophe(title, misspelling.Word, withApostrophe)), misspelling.Word, withApostrophe)
            : misspelling.Word;
        if (word is not null)
        {
            await AddAsync(list, word);
        }
    }

    private async Task AddAsync(WordListFile list, string word)
    {
        try
        {
            await list.AddAsync(word);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            logger.LogError(exception, "Couldn't add a word to {Path}.", list.Path);
            await dialogs.ShowAsync(FileDialogs.Message("Couldn't Add Word", $"\"{word}\" couldn't be added to \"{list.Path}\": {exception.Message}"));
            return;
        }

        WordsChanged?.Invoke();
    }

    private Task<WordList?> DictionaryAsync(NoteDocument note)
    {
        var language = note.Settings.Spelling.Language;
        if (!dictionaries.TryGetValue(language.Code, out var loading))
        {
            loading = Task.Run(() => LoadDictionary(language));
            dictionaries[language.Code] = loading;
        }

        return loading;
    }

    private WordList? LoadDictionary(SpellingLanguage language)
    {
        var assembly = typeof(SpellChecker).Assembly;
        using var dictionaryStream = assembly.GetManifestResourceStream($"Dictionaries/{language.Dictionary}.dic");
        using var affixStream = assembly.GetManifestResourceStream($"Dictionaries/{language.Dictionary}.aff");
        if (dictionaryStream is null || affixStream is null)
        {
            logger.LogError("The {Language} dictionary isn't bundled, so spellcheck is off.", language.Code);
            return null;
        }

        return WordList.CreateFromStreams(dictionaryStream, affixStream);
    }
}
