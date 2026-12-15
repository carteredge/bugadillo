using Bugadillo.Core.Dialogs;
using Bugadillo.Core.Documents;
using Bugadillo.Core.Markdown;
using Bugadillo.Core.Settings;
using Bugadillo.Core.Spelling;
using Bugadillo.Tests.Fakes;
using Microsoft.Extensions.Logging.Abstractions;

namespace Bugadillo.Core.Tests.Spelling;

public sealed class SpellCheckerTests : IDisposable
{
    private readonly List<WorkspaceHarness> harnesses = [];
    private readonly SpellingSettings settings = new() { SuggestionLimit = 3 };
    private WorkspaceHarness harness = null!;

    private DialogAnswers Answers => harness.Answers;

    public void Dispose()
    {
        foreach (var created in harnesses)
        {
            created.Dispose();
        }
    }

    private async Task<(NoteDocument Note, SpellChecker Spelling)> CreateAsync(bool openNote = true, string? programSettings = null)
    {
        harness = await WorkspaceHarness.CreateAsync(programSettings: programSettings);
        harnesses.Add(harness);
        await harness.StartAsync();
        if (openNote)
        {
            await harness.OpenAsync(await harness.WriteNoteAsync("note.md", "# Note"));
        }
        else
        {
            harness.Workspace.NewNote();
        }

        return (harness.Note, NewChecker());
    }

    private SpellChecker NewChecker() => new(harness.UserData, harness.Dialogs, settings, NullLogger<SpellChecker>.Instance);
    private static Misspelling Word(string word) => new(new TextRange(0, word.Length), word, []);

    private static IEnumerable<string> Words(string text, IReadOnlyList<TextRange> ranges) =>
        ranges.Select(range => text[range.Start..range.End]);

    [Fact]
    public async Task Misspellings_AreFoundWithTheUSDictionary()
    {
        var (note, spelling) = await CreateAsync();
        const string text = "The quick brwon fox can’t jump over teh color, colour or Paris.";

        Assert.Equal(["brwon", "teh", "colour"], Words(text, await spelling.MisspellingsAsync(note, text)));
    }

    [Fact]
    public async Task TheNotesOwnSetting_WinsOverTheProgramSetting()
    {
        var (note, spelling) = await CreateAsync(programSettings: "spellcheck:\n  enabled: false\n");

        Assert.Empty(await spelling.MisspellingsAsync(note, "teh"));
        Assert.False(SpellChecker.IsEnabled(note, "teh"));
        Assert.True(SpellChecker.IsEnabled(note, "---\nspellcheck: true\n---\nteh"));
        Assert.Single(await spelling.MisspellingsAsync(note, "---\nspellcheck: true\n---\nteh"));
    }

    [Fact]
    public async Task At_GivesTheMisspelledWordAndLimitedSuggestions()
    {
        var (note, spelling) = await CreateAsync();
        const string text = "Fix teh word.";

        var misspelling = await spelling.AtAsync(note, text, 7);

        Assert.NotNull(misspelling);
        Assert.Equal("teh", misspelling.Word);
        Assert.Equal(new TextRange(4, 7), misspelling.Range);
        Assert.Contains("the", misspelling.Suggestions);
        Assert.True(misspelling.Suggestions.Count <= 3);
        Assert.Null(await spelling.AtAsync(note, text, 1));
        Assert.Null(await spelling.AtAsync(note, "---\nspellcheck: false\n---\nteh", 27));
    }

    [Fact]
    public async Task AddedWords_CountForEveryNote_OrForTheProject()
    {
        var (note, spelling) = await CreateAsync();
        var changes = 0;
        spelling.WordsChanged += () => changes++;

        await spelling.AddToProgramWordsAsync(Word("Zorblat"));
        await spelling.AddToProjectWordsAsync(note, Word("Quixly"));

        Assert.Empty(await spelling.MisspellingsAsync(note, "Zorblat Quixly"));
        Assert.Equal(2, changes);
        Assert.Equal("Zorblat\n", File.ReadAllText(Path.Combine(harness.AppData.Path, "dictionary.txt")));
        Assert.Equal("Quixly\n", File.ReadAllText(Path.Combine(harness.Notes.Path, ".bdproj", "dictionary.txt")));
        Assert.True(SpellChecker.CanAddToProject(note));
    }

    [Fact]
    public async Task AnUntitledNote_HasNoProjectWordList()
    {
        var (note, spelling) = await CreateAsync(openNote: false);

        await spelling.AddToProjectWordsAsync(note, Word("Quixly"));

        Assert.False(SpellChecker.CanAddToProject(note));
        Assert.Single(await spelling.MisspellingsAsync(note, "Quixly"));
    }

    [Fact]
    public async Task IgnoreAll_LastsUntilTheAppCloses()
    {
        var (note, spelling) = await CreateAsync();
        var changed = false;
        spelling.WordsChanged += () => changed = true;

        spelling.IgnoreAll("Zorblat");

        Assert.True(changed);
        Assert.Empty(await spelling.MisspellingsAsync(note, "Zorblat"));
        Assert.Single(await NewChecker().MisspellingsAsync(note, "Zorblat"));
    }

    [Fact]
    public async Task AWordThatCantBeSaved_IsReported()
    {
        var (note, spelling) = await CreateAsync();
        Directory.CreateDirectory(Path.Combine(harness.Notes.Path, ".bdproj", "dictionary.txt"));
        Answers.Then(null);

        await spelling.AddToProjectWordsAsync(note, Word("Quixly"));

        Assert.Equal("Couldn't Add Word", Assert.Single(Answers.Shown).Title);
    }

    [Fact]
    public async Task AnUnreadableWordList_IsTreatedAsEmpty()
    {
        var (note, spelling) = await CreateAsync();
        Directory.CreateDirectory(Path.Combine(harness.AppData.Path, "dictionary.txt"));

        Assert.Single(await spelling.MisspellingsAsync(note, "Zorblat"));
    }

    [Fact]
    public async Task SkipOptions_ComeFromTheSettings()
    {
        var (note, spelling) = await CreateAsync(programSettings: "spellcheck:\n  skipAllCaps: true\n  skipWordsWithDigits: false\n");

        Assert.Equal(["abcz9"], Words("NASAZ abcz9", await spelling.MisspellingsAsync(note, "NASAZ abcz9")));
    }

    [Fact]
    public async Task ALeadingApostrophe_IsOptional()
    {
        var (note, spelling) = await CreateAsync();
        await File.WriteAllTextAsync(Path.Combine(harness.AppData.Path, "dictionary.txt"), "'tis\n");

        Assert.Empty(await spelling.MisspellingsAsync(note, "'Tis 'twas, and 'quoted' words ’tis."));
        Assert.Single(await spelling.MisspellingsAsync(note, "tis"));
    }

    [Fact]
    public async Task AMisspellingAfterALeadingApostrophe_OffersBothForms()
    {
        var (note, spelling) = await CreateAsync();

        var misspelling = await spelling.AtAsync(note, "So 'Tiz the season", 5);

        Assert.Equal(("Tiz", "'Tiz"), (misspelling!.Word, misspelling.WithApostrophe));
        Assert.Equal(new TextRange(4, 7), misspelling.Range);
        Assert.Null((await spelling.AtAsync(note, "So Tiz", 4))!.WithApostrophe);
    }

    [Theory]
    [InlineData("withApostrophe", "'Tiz\n")]
    [InlineData("withoutApostrophe", "Tiz\n")]
    public async Task AddingAWordAfterALeadingApostrophe_AsksWhichForm(string choice, string saved)
    {
        var (note, spelling) = await CreateAsync();
        Answers.Then(choice);

        await spelling.AddToProgramWordsAsync(new Misspelling(new TextRange(1, 4), "Tiz", [], "'Tiz"));

        var dialog = Assert.Single(Answers.Shown);
        Assert.Equal("Add to Dictionary", dialog.Title);
        Assert.Equal(["'Tiz", "Tiz"], dialog.Choices.Select(option => option.Label));
        Assert.Null(dialog.Message);
        Assert.Equal(DialogLayout.Links, dialog.Layout);
        Assert.Equal(saved, File.ReadAllText(Path.Combine(harness.AppData.Path, "dictionary.txt")));
    }

    [Fact]
    public async Task CancellingTheFormDialog_AddsNothing()
    {
        var (note, spelling) = await CreateAsync();
        var changed = false;
        spelling.WordsChanged += () => changed = true;

        await spelling.AddToProjectWordsAsync(note, new Misspelling(new TextRange(1, 4), "Tiz", [], "'Tiz"));

        Assert.Equal("Add to Project Dictionary", Assert.Single(Answers.Shown).Title);
        Assert.False(File.Exists(Path.Combine(harness.Notes.Path, ".bdproj", "dictionary.txt")));
        Assert.False(changed);
    }
}