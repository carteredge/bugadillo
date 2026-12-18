using Bugadillo.Core.Dialogs;
using Bugadillo.Core.Documents;
using Bugadillo.Core.Files;
using Bugadillo.Core.Projects;
using Bugadillo.Core.Settings;
using Bugadillo.Tests.Fakes;
using static Bugadillo.Tests.Fakes.WorkspaceHarness;

namespace Bugadillo.Core.Tests.Documents;

// A note's file handling: saving, Auto Save, recovery copies, line endings, outside changes, and its settings.
public sealed class NoteDocumentTests : IAsyncLifetime
{
    private WorkspaceHarness harness = null!;

    private DialogAnswers Answers => harness.Answers;

    private FakeWindowHost Window => harness.Window;

    private string RecoveryFolder => harness.RecoveryFolder;

    public async Task InitializeAsync() => harness = await WorkspaceHarness.CreateAsync();

    public Task DisposeAsync()
    {
        harness.Dispose();
        return Task.CompletedTask;
    }

    private async Task<NoteDocument> NewNoteAsync()
    {
        await harness.StartAsync();
        harness.Workspace.NewNote();
        return harness.Note;
    }

    private async Task<NoteDocument> OpenAsync(string path)
    {
        await harness.StartAsync();
        return await harness.OpenAsync(path);
    }

    [Fact]
    public async Task ANewNote_IsUntitled_AndTheTitleShowsUnsavedChanges()
    {
        var note = await NewNoteAsync();
        Assert.Equal("Untitled — Bugadillo", Window.Title);

        var changes = 0;
        note.Changed += () => changes++;
        Type(note, "# Plan");

        Assert.True(note.IsDirty);
        Assert.Equal("● Untitled — Bugadillo", Window.Title);
        Assert.Equal(1, changes);
        Assert.Empty(Answers.Shown);
    }

    [Fact]
    public async Task APause_RefreshesTheTitle_AndWritesARecoveryCopyOfAnUntitledNote()
    {
        var note = await NewNoteAsync();
        Type(note, "# Plan");

        await note.RunDueWorkAsync();
        Assert.False(Directory.Exists(RecoveryFolder));

        await harness.PauseAsync(note);
        Assert.Equal("● Plan — Bugadillo", Window.Title);
        Assert.Equal(2, Directory.GetFiles(RecoveryFolder).Length);

        Type(note, "");
        await harness.PauseAsync(note);
        Assert.Empty(Directory.GetFiles(RecoveryFolder));
    }

    [Fact]
    public async Task SavingAnUntitledNote_AsksWhereWithTheTitleAsTheName()
    {
        var note = await NewNoteAsync();
        Type(note, "# Plan\n");
        await harness.PauseAsync(note);
        var path = harness.Notes.File("Plan.md");
        harness.FileDialogs.SaveAnswers.Enqueue(path);

        Assert.True(await note.SaveAsync());

        Assert.Equal(("Plan.md", null), harness.FileDialogs.SaveRequests.Single());
        Assert.Equal("# Plan\n", await File.ReadAllTextAsync(path));
        Assert.Equal(path, note.NotePath);
        Assert.False(note.IsDirty);
        Assert.False(note.Text.IsDirty);
        Assert.Equal([path], note.RecentFiles);
        Assert.Equal(path, harness.Watcher.WatchedPath);
        Assert.Empty(Directory.GetFiles(RecoveryFolder));
        Assert.Equal("Plan — Bugadillo", Window.Title);
    }

    [Fact]
    public async Task TheTitle_FollowsTheProjectsLowestTitleHeadingLevel()
    {
        var path = await harness.WriteNoteAsync("ideas.md", "### Detail\n\n## Section\n");
        await File.WriteAllTextAsync(harness.Notes.File(ProjectFile.FileName), "notes:\n  lowestTitleHeadingLevel: 2\n");

        var note = await OpenAsync(path);
        Assert.Equal("Section — Bugadillo", Window.Title);

        note.Project!.Set(SettingDefinitions.LowestTitleHeadingLevel, "1");
        note.ApplySettings();
        Assert.Equal("ideas", note.Title);
    }

    [Fact]
    public async Task OpenFile_LoadsTheNote_AndRemembersIt()
    {
        var path = await harness.WriteNoteAsync("ideas.md", "# Ideas\r\n\r\ntext\r\n");

        var note = await OpenAsync(path);

        Assert.Equal("# Ideas\n\ntext\n", note.Text.Text);
        Assert.Equal(path, note.NotePath);
        Assert.Equal("Ideas", note.Title);
        Assert.Equal([path], note.RecentFiles);
        Assert.False(note.IsReadOnly);
        Assert.False(note.IsDirty);
    }

    [Fact]
    public async Task AFileThatCantBeWritten_IsReported_AndStaysUnsaved()
    {
        var note = await NewNoteAsync();
        Type(note, "text");
        harness.FileDialogs.SaveAnswers.Enqueue(Path.Combine(harness.Notes.Path, "missing", "note.md"));
        Answers.Then("ok");

        Assert.False(await note.SaveAsAsync());

        Assert.Equal("Couldn't Save", Answers.Shown.Single().Title);
        Assert.True(note.IsDirty);
        Assert.Null(note.NotePath);
    }

    [Fact]
    public async Task AFileThatIsntUtf8_OpensReadOnly_AndSaveAsStillWorks()
    {
        var path = harness.Notes.File("old.txt");
        await File.WriteAllBytesAsync(path, [(byte)'c', (byte)'a', (byte)'f', 0xE9]);
        Answers.Then("ok");

        var note = await OpenAsync(path);
        Assert.True(note.IsReadOnly);
        Assert.Equal("Opened Read-Only", Answers.Shown.Single().Title);

        Type(note, "café");
        Assert.False(await note.SaveAsync());
        Assert.Equal(4, new FileInfo(path).Length);

        var copy = harness.Notes.File("copy.md");
        harness.FileDialogs.SaveAnswers.Enqueue(copy);
        Answers.Then("save");
        Assert.True(await note.ConfirmDiscardAsync());
        Assert.Equal("café", await File.ReadAllTextAsync(copy));
        Assert.False(note.IsReadOnly);
        Assert.Equal(copy, note.NotePath);
    }

    [Theory]
    [InlineData("convert", "a\nb")]
    [InlineData("keep", "a\r\nb")]
    public async Task AFileWithOtherLineEndings_AsksOncePerOpening(string choice, string expected)
    {
        var path = await harness.WriteNoteAsync("crlf.md", "a\r\n");
        var note = await OpenAsync(path);
        Answers.Then(choice);

        Type(note, "a\nb");
        await note.SaveAsync();
        Type(note, "a\nb\n");
        await note.SaveAsync();

        Assert.Single(Answers.Shown);
        Assert.Equal(expected + LineEndings.Apply("\n", choice == "keep" ? LineEnding.CrLf : LineEnding.Lf), await File.ReadAllTextAsync(path));
    }

    [Fact]
    public async Task CancelingTheLineEndingQuestion_CancelsTheSave()
    {
        var path = await harness.WriteNoteAsync("crlf.md", "a\r\n");
        var note = await OpenAsync(path);
        Answers.Then(null);
        Type(note, "b");

        Assert.False(await note.SaveAsync());
        Assert.Equal("a\r\n", await File.ReadAllTextAsync(path));
    }

    [Fact]
    public async Task DoNotAskAgain_RemembersTheLineEndingAnswer()
    {
        var first = await harness.WriteNoteAsync("first.md", "a\r\n");
        var note = await OpenAsync(first);
        Answers.Then("keep", FileDialogs.DoNotAskAgain);
        Type(note, "b\n");
        await note.SaveAsync();

        var second = await harness.WriteNoteAsync("second.md", "c\r\n");
        var other = await harness.OpenAsync(second);
        Type(other, "d\n");
        await other.SaveAsync();

        Assert.Single(Answers.Shown);
        Assert.Equal("keep", harness.UserData.State.Get(UserData.LineEndingAnswerKey));
        Assert.Equal("d\r\n", await File.ReadAllTextAsync(second));
    }

    [Theory]
    [InlineData("lf", "x\ny")]
    [InlineData("crlf", "x\r\ny")]
    [InlineData("default", "x\ny")]
    public async Task AFileWithMixedLineEndings_AsksWhichToUse(string choice, string expected)
    {
        var path = await harness.WriteNoteAsync("mixed.md", "a\r\nb\n");
        var note = await OpenAsync(path);
        Answers.Then(choice);
        Type(note, "x\ny");

        await note.SaveAsync();

        Assert.Equal(["LF", "CRLF", "Default (LF)", "Cancel"], Answers.Shown.Single().Choices.Select(item => item.Label));
        Assert.Equal(expected, await File.ReadAllTextAsync(path));
    }

    [Fact]
    public async Task TheMixedLineEndingAnswer_CanBeRemembered_OrCanceled()
    {
        var path = await harness.WriteNoteAsync("mixed.md", "a\r\nb\n");
        var note = await OpenAsync(path);
        Answers.Then(null).Then("default", FileDialogs.DoNotAskAgain);
        Type(note, "x\ny");

        Assert.False(await note.SaveAsync());
        Assert.True(await note.SaveAsync());
        Assert.Equal("default", harness.UserData.State.Get(UserData.MixedLineEndingAnswerKey));

        var other = await harness.WriteNoteAsync("mixed2.md", "a\r\nb\n");
        var second = await harness.OpenAsync(other);
        Type(second, "z\nz");
        await second.SaveAsync();
        Assert.Equal(2, Answers.Shown.Count);
        Assert.Equal("z\nz", await File.ReadAllTextAsync(other));
    }

    [Fact]
    public async Task AutoSave_SavesAfterAPause_WhenTheProjectTurnsItOn()
    {
        var path = await harness.WriteNoteAsync("note.md", "a");
        await File.WriteAllTextAsync(harness.Notes.File(ProjectFile.FileName), "saving:\n  autoSave: true\n");
        var note = await OpenAsync(path);
        Assert.True(note.AutoSaveSetByProject);

        Type(note, "auto");
        await harness.PauseAsync(note);

        Assert.Equal("auto", await File.ReadAllTextAsync(path));
        Assert.False(note.IsDirty);
    }

    [Fact]
    public async Task TurningAutoSaveOn_SavesUnsavedChangesWithoutAnotherEdit()
    {
        var path = await harness.WriteNoteAsync("note.md", "a");
        var note = await OpenAsync(path);
        Type(note, "b");

        await harness.Workspace.ToggleAutoSaveAsync();
        await harness.PauseAsync(note);

        Assert.True(note.Settings.AutoSave);
        Assert.True(harness.Workspace.ProgramAutoSave);
        Assert.Equal("true", harness.UserData.Settings.Get(SettingDefinitions.AutoSave));
        Assert.Equal("b", await File.ReadAllTextAsync(path));
    }

    [Fact]
    public async Task TogglingAutoSave_ChangesTheProject_WhenTheProjectSetsIt()
    {
        var path = await harness.WriteNoteAsync("note.md", "a");
        var projectFile = harness.Notes.File(ProjectFile.FileName);
        await File.WriteAllTextAsync(projectFile, "version: 1\nsaving:\n  autoSave: false\n");
        var note = await OpenAsync(path);

        await harness.Workspace.ToggleAutoSaveAsync();
        Assert.True(note.Settings.AutoSave);
        Assert.True(note.AutoSaveSetByProject);
        Assert.Contains("autoSave: true", await File.ReadAllTextAsync(projectFile));

        // Matching the program setting again, the project still keeps its own value.
        await harness.Workspace.ToggleAutoSaveAsync();
        Assert.False(note.Settings.AutoSave);
        Assert.True(note.AutoSaveSetByProject);
        Assert.Contains("autoSave: false", await File.ReadAllTextAsync(projectFile));
        Assert.Null(harness.UserData.Settings.Get(SettingDefinitions.AutoSave));
    }

    [Fact]
    public async Task LosingFocus_SavesWithAutoSave_OnlyWhenThatIsOn()
    {
        var path = await harness.WriteNoteAsync("note.md", "a");
        var note = await OpenAsync(path);
        Type(note, "b");
        Window.Deactivate();
        await harness.SettleAsync();
        Assert.Equal("a", await File.ReadAllTextAsync(path));

        await harness.Workspace.ToggleAutoSaveAsync();
        Window.Deactivate();
        await harness.SettleAsync();
        Assert.Equal("b", await File.ReadAllTextAsync(path));
    }

    [Fact]
    public async Task AnOutsideChange_ReloadsANoteWithoutUnsavedChanges()
    {
        var path = await harness.WriteNoteAsync("note.md", "a");
        var note = await OpenAsync(path);
        var loads = 0;
        var updates = 0;
        note.NoteLoaded += () => loads++;
        note.Text.Updated += () => updates++;

        await File.WriteAllTextAsync(path, "# Changed");
        harness.Watcher.Changed!();
        await harness.SettleAsync();

        Assert.Equal("# Changed", note.Text.Text);
        Assert.Equal("Changed", note.Title);
        Assert.Equal((1, 1), (loads, updates));
        Assert.Empty(Answers.Shown);
    }

    [Fact]
    public async Task TheAppsOwnSave_IsNotAnOutsideChange()
    {
        var path = await harness.WriteNoteAsync("note.md", "a");
        var note = await OpenAsync(path);
        Type(note, "b");
        await note.SaveAsync();
        var loads = 0;
        note.NoteLoaded += () => loads++;

        harness.Watcher.Changed!();
        await harness.SettleAsync();

        Assert.Equal(0, loads);
    }

    [Theory]
    [InlineData("keepMine")]
    [InlineData(null)]
    public async Task AnOutsideChange_WithUnsavedChanges_CanBeKept(string? choice)
    {
        var path = await harness.WriteNoteAsync("note.md", "a");
        var note = await OpenAsync(path);
        Type(note, "mine");
        Answers.Then(choice);

        await File.WriteAllTextAsync(path, "theirs");
        harness.Watcher.Changed!();
        await harness.SettleAsync();

        Assert.Equal("mine", note.Text.Text);
        Assert.True(note.IsDirty);
        Type(note, "theirs");
        Assert.False(note.Text.IsDirty);
    }

    [Fact]
    public async Task AnOutsideChange_WithUnsavedChanges_CanBeReloaded()
    {
        var path = await harness.WriteNoteAsync("note.md", "a");
        var note = await OpenAsync(path);
        Type(note, "mine");
        Answers.Then("reload");

        await File.WriteAllTextAsync(path, "theirs");
        harness.Watcher.Changed!();
        await harness.SettleAsync();

        Assert.Equal("theirs", note.Text.Text);
        Assert.False(note.IsDirty);
    }

    [Fact]
    public async Task AFileDeletedOutside_StaysOpenAsMissing_UnsavedOnlyIfEdited_AndSavingRecreatesIt()
    {
        var path = await harness.WriteNoteAsync("note.md", "a");
        var note = await OpenAsync(path);
        Answers.Then("ok");

        File.Delete(path);
        harness.Watcher.Gone!();
        await harness.SettleAsync();
        harness.Watcher.Gone!();
        await harness.SettleAsync();

        Assert.Equal("File Not Found", Answers.Shown.Single().Title);
        Assert.True(note.IsMissing);
        Assert.False(note.IsDirty);
        Assert.Equal(new RecoveryCopy(note.UnsavedCopy()!.Key, "a", note.UnsavedCopy()!.SavedAt, IsUnedited: true), note.UnsavedCopy());
        Assert.Equal(2, Directory.GetFiles(RecoveryFolder).Length);

        Type(note, "ab");
        Assert.True(note.IsDirty);
        Assert.False(note.UnsavedCopy()!.IsUnedited);
        Assert.Equal("a", note.MissingCopy()!.Text);
        Type(note, "a");
        await harness.PauseAsync(note);
        Assert.Equal(2, Directory.GetFiles(RecoveryFolder).Length);

        Assert.True(await note.SaveAsync());
        Assert.Equal("a", await File.ReadAllTextAsync(path));
        Assert.False(note.IsMissing);
        Assert.Null(note.MissingCopy());
        Assert.Empty(Directory.GetFiles(RecoveryFolder));
    }

    [Theory]
    [InlineData("notes.txt", true, "notes.txt")]
    [InlineData("index.yaml", true, "index.yaml")]
    [InlineData("note.md", false, "Heading")]
    public async Task TextAndDataFiles_AreEditedAsPlainText_TitledByTheirFileName_AndNeverSpellchecked(string name, bool plain, string title)
    {
        var note = await OpenAsync(await harness.WriteNoteAsync(name, "# Heading\n\nZorblat"));

        Assert.Equal((plain, title), (note.IsPlainText, note.Title));
        Assert.Equal(!plain, Bugadillo.Core.Spelling.SpellChecker.IsEnabled(note, note.Text.Text));
    }

    [Fact]
    public async Task AMissingFileThatComesBack_IsNoLongerMissing()
    {
        var path = await harness.WriteNoteAsync("note.md", "a");
        var note = await OpenAsync(path);
        Answers.Then("ok");
        File.Delete(path);
        harness.Watcher.Gone!();
        await harness.SettleAsync();

        await File.WriteAllTextAsync(path, "back");
        harness.Watcher.Changed!();
        await harness.SettleAsync();

        Assert.False(note.IsMissing);
        Assert.Equal("back", note.Text.Text);
    }

    [Fact]
    public async Task ARename_MovesTheNoteToItsNewPath_WithItsRecoveryCopy_AndRecentFile()
    {
        var path = await harness.WriteNoteAsync("note.md", "a");
        var note = await OpenAsync(path);
        Type(note, "edited");
        await harness.PauseAsync(note);
        var renamed = harness.Notes.File("renamed.md");
        File.Move(path, renamed);

        harness.Watcher.Renamed!(renamed);
        await harness.SettleAsync();

        Assert.Equal(renamed, note.NotePath);
        Assert.Equal(renamed, harness.Watcher.WatchedPath);
        Assert.Equal("renamed", note.Title);
        Assert.Equal([renamed], note.RecentFiles);
        Assert.False(note.IsMissing);
        Assert.Equal(renamed, (await new RecoveryStore(RecoveryFolder).AllAsync()).Single().Key.NotePath);

        await note.MoveToAsync(renamed);
        Assert.Equal(renamed, note.NotePath);
    }

    [Fact]
    public async Task AnUneditedCopyOfAMissingNote_RestoresAsMissing_AndNotUnsaved()
    {
        var note = await NewNoteAsync();
        var gone = harness.Notes.File("gone.md");

        await note.RestoreAsync(new RecoveryCopy(RecoveryKey.For(gone), "kept", DateTimeOffset.UtcNow, IsUnedited: true));

        Assert.True(note.IsMissing);
        Assert.False(note.IsDirty);
        Assert.Equal("kept", note.Text.Text);
        Type(note, "kept!");
        Assert.True(note.IsDirty);
    }

    [Fact]
    public async Task ProjectFile_IsNullForAnUntitledNote_AndBesideASavedOne()
    {
        var note = await NewNoteAsync();
        Assert.Null(await note.ProjectFileAsync());
        Assert.False(await note.EnsureSavedAsync("unused"));

        var path = await harness.WriteNoteAsync("note.md", "a");
        var saved = await harness.OpenAsync(path);
        Assert.True(await saved.EnsureSavedAsync("unused"));
        Assert.Equal(harness.Notes.File(ProjectFile.FileName), (await saved.ProjectFileAsync())!.Path);
    }

    [Fact]
    public async Task AProjectFileThatIsBroken_IsIgnored()
    {
        var path = await harness.WriteNoteAsync("note.md", "a");
        await File.WriteAllTextAsync(harness.Notes.File(ProjectFile.FileName), "[broken");

        var note = await OpenAsync(path);

        Assert.NotNull(note.Project!.Error);
        Assert.False(note.Settings.AutoSave);
    }

    [Fact]
    public async Task ASettingsFileThatCantBeWritten_IsReported()
    {
        using var broken = await WorkspaceHarness.CreateAsync(programSettings: "[broken");
        await broken.StartAsync();
        broken.Answers.Then("ok");

        await broken.Workspace.ToggleAutoSaveAsync();

        Assert.Equal("Couldn't Save Settings", broken.Answers.Shown.Single().Title);
    }

    [Fact]
    public async Task AnInvalidProjectValue_IsIgnored()
    {
        var path = await harness.WriteNoteAsync("note.md", "a");
        await File.WriteAllTextAsync(harness.Notes.File(ProjectFile.FileName), "saving:\n  lineEnding: cr\n");

        var note = await OpenAsync(path);

        Assert.Equal(LineEnding.Lf, note.Settings.LineEnding);
        Assert.Single(note.Settings.Problems);
    }

    [Fact]
    public async Task DueWork_BeforeAnyEdit_DoesNothing()
    {
        var note = await NewNoteAsync();

        await note.RunDueWorkAsync();

        Assert.Null(note.Scheduler.DueAt);
        Assert.False(Directory.Exists(RecoveryFolder));
    }

    [Fact]
    public async Task ARecoveryCopyThatCantBeDeleted_DoesNotStopTheNote()
    {
        var note = await NewNoteAsync();
        Type(note, "draft");
        await harness.PauseAsync(note);
        var copy = Directory.GetFiles(RecoveryFolder, "*.md").Single();
        await using var locked = new FileStream(copy, FileMode.Open, FileAccess.Read, FileShare.None);
        Answers.Then("dontSave");

        Assert.True(await harness.Workspace.CloseAsync(harness.Workspace.ActiveTab!));
    }

    [Fact]
    public async Task SwitchingTabs_SavesWithAutoSave_UnlessTheSettingIsOff()
    {
        var path = await harness.WriteNoteAsync("note.md", "a");
        var note = await OpenAsync(path);
        await harness.Workspace.ToggleAutoSaveAsync();
        Type(note, "b");

        harness.Workspace.NewTab();
        await harness.SettleAsync();
        Assert.Equal("b", await File.ReadAllTextAsync(path));

        harness.UserData.Settings.Set(SettingDefinitions.SaveOnTabSwitch, "false");
        note.ApplySettings();
        harness.Workspace.Activate(harness.Workspace.ActiveGroup.Tabs[0]);
        Type(note, "c");
        harness.Workspace.NewTab();
        await harness.SettleAsync();
        Assert.Equal("b", await File.ReadAllTextAsync(path));
    }
}
