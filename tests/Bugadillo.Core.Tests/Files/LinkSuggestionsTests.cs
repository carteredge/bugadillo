using Bugadillo.Core.Documents;
using Bugadillo.Core.Files;
using Bugadillo.Tests.Fakes;
using Microsoft.Extensions.Logging.Abstractions;

namespace Bugadillo.Core.Tests.Files;

public sealed class LinkSuggestionsTests : IDisposable
{
    private WorkspaceHarness harness = null!;

    public void Dispose() => harness.Dispose();

    private async Task<(NoteDocument Note, LinkSuggestions Suggestions)> CreateAsync(bool notesFolderIsProject = true, string notePath = "Work/plan.md")
    {
        harness = await WorkspaceHarness.CreateAsync(notesFolderIsProject: notesFolderIsProject);
        await harness.StartAsync();
        Directory.CreateDirectory(harness.Notes.File("Work"));
        Directory.CreateDirectory(harness.Notes.File(".git"));
        await harness.WriteNoteAsync("Work/plan.md", "# Plan\n\n## Steps\n");
        await harness.WriteNoteAsync("Work/meeting notes.md", "# Meeting Notes\n\n## Agenda\n\n## Action Items\n\n## Agenda\n");
        await harness.WriteNoteAsync("ideas.md", "No heading here.");
        await harness.WriteNoteAsync("readme.txt", "# Not a note");
        await harness.WriteNoteAsync(".git/hidden.md", "# Hidden");
        var note = await harness.OpenAsync(harness.Notes.File(notePath));
        return (note, new LinkSuggestions(new NoteTexts(harness.OpenNotes, NullLogger<NoteTexts>.Instance)));
    }

    [Fact]
    public async Task Notes_AreTheProjectsOtherNotes_ByTitle_WithLinksFromThisNotesFolder()
    {
        var (note, suggestions) = await CreateAsync();

        var notes = (await suggestions.NotesAsync(note)).OrderBy(suggestion => suggestion.Title).ToList();

        Assert.Equal(
            [
                new NoteSuggestion("ideas", "ideas.md", "../ideas.md"),
                new NoteSuggestion("Meeting Notes", Path.Combine("Work", "meeting notes.md"), "meeting%20notes.md"),
            ],
            notes);
    }

    [Fact]
    public async Task Notes_UseAnOpenNotesUnsavedTitle()
    {
        var (note, suggestions) = await CreateAsync();
        var ideas = await harness.OpenAsync(harness.Notes.File("ideas.md"));
        WorkspaceHarness.Type(ideas, "# Better Ideas");

        var titles = (await suggestions.NotesAsync(note)).Select(suggestion => suggestion.Title);

        Assert.Contains("Better Ideas", titles);
    }

    [Fact]
    public async Task OutsideAProject_NotesComeFromTheNotesOwnFolderAndBelow()
    {
        var (note, suggestions) = await CreateAsync(notesFolderIsProject: false);

        var notes = await suggestions.NotesAsync(note);

        Assert.Equal([new NoteSuggestion("Meeting Notes", "meeting notes.md", "meeting%20notes.md")], notes);
    }

    [Fact]
    public async Task AnUntitledNote_IsOnlyOfferedItsOwnHeadings()
    {
        var (_, suggestions) = await CreateAsync();
        harness.Workspace.NewNote();
        var untitled = harness.Note;

        Assert.Empty(await suggestions.NotesAsync(untitled));
        Assert.Empty(await suggestions.HeadingsByNameAsync(untitled, "", "Plan"));
        Assert.Empty(await suggestions.HeadingsByLinkAsync(untitled, "", "Work/plan.md"));
        Assert.Equal([new HeadingSuggestion("Mine", "", "#mine")], await suggestions.HeadingsByNameAsync(untitled, "# Mine", " "));
    }

    [Fact]
    public async Task HeadingsByName_MatchTitleOrFileName_IgnoringCase()
    {
        var (note, suggestions) = await CreateAsync();
        var expected = new[]
        {
            new HeadingSuggestion("Meeting Notes", Path.Combine("Work", "meeting notes.md"), "meeting%20notes.md#meeting-notes"),
            new HeadingSuggestion("Agenda", Path.Combine("Work", "meeting notes.md"), "meeting%20notes.md#agenda"),
            new HeadingSuggestion("Action Items", Path.Combine("Work", "meeting notes.md"), "meeting%20notes.md#action-items"),
            new HeadingSuggestion("Agenda", Path.Combine("Work", "meeting notes.md"), "meeting%20notes.md#agenda-1"),
        };

        Assert.Equal(expected, await suggestions.HeadingsByNameAsync(note, "", "meeting NOTES"));
        Assert.Equal(expected, await suggestions.HeadingsByNameAsync(note, "", "meeting notes.md"));
        Assert.Empty(await suggestions.HeadingsByNameAsync(note, "", "nothing"));
    }

    [Fact]
    public async Task HeadingsWithNoName_AreThisNotesCurrentHeadings()
    {
        var (note, suggestions) = await CreateAsync();

        var headings = await suggestions.HeadingsByNameAsync(note, "# Typed\n\n## Not Saved Yet\n", "");

        Assert.Equal([new HeadingSuggestion("Typed", "", "#typed"), new HeadingSuggestion("Not Saved Yet", "", "#not-saved-yet")], headings);
        Assert.Equal(headings, await suggestions.HeadingsByLinkAsync(note, "# Typed\n\n## Not Saved Yet\n", " "));
    }

    [Fact]
    public async Task HeadingsByLink_FollowTheLinkFromThisNote()
    {
        var (note, suggestions) = await CreateAsync(notePath: "ideas.md");

        var headings = await suggestions.HeadingsByLinkAsync(note, "", "Work/plan.md");

        Assert.Equal(
            [
                new HeadingSuggestion("Plan", Path.Combine("Work", "plan.md"), "Work/plan.md#plan"),
                new HeadingSuggestion("Steps", Path.Combine("Work", "plan.md"), "Work/plan.md#steps"),
            ],
            headings);
        Assert.Empty(await suggestions.HeadingsByLinkAsync(note, "", "Work/missing.md"));
        Assert.Empty(await suggestions.HeadingsByLinkAsync(note, "", "readme.txt"));
    }
}
