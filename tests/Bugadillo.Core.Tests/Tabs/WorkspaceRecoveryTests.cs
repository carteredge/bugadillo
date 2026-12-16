using Bugadillo.Core.Files;
using Bugadillo.Core.Tabs;
using Bugadillo.Tests.Fakes;
using static Bugadillo.Tests.Fakes.WorkspaceHarness;

namespace Bugadillo.Core.Tests.Tabs;

public sealed class WorkspaceRecoveryTests : IAsyncLifetime
{
    private WorkspaceHarness harness = null!;

    private Workspace Workspace => harness.Workspace;

    private RecoveryStore Store => new(harness.RecoveryFolder);

    private int FilesLeft => Directory.Exists(harness.RecoveryFolder) ? Directory.GetFiles(harness.RecoveryFolder).Length : 0;

    public async Task InitializeAsync() => harness = await WorkspaceHarness.CreateAsync();

    public Task DisposeAsync()
    {
        harness.Dispose();
        return Task.CompletedTask;
    }

    private Task WriteCopyAsync(string? path, string text, int minutesAgo = 0) =>
        Store.WriteAsync(RecoveryKey.For(path), text, harness.Clock.Now.AddMinutes(-minutesAgo));

    private async Task<Tab> StartWithCopiesAsync()
    {
        await harness.StartAsync();
        return Assert.Single(Workspace.AllTabs, tab => tab.Kind == TabKind.Recovery);
    }

    private string[] TabTitles => Workspace.AllTabs.Select(tab => tab.Title).ToArray();

    [Fact]
    public async Task AfterACrash_TheRecoveryTabListsEveryCopy_NewestFirst_WithoutAsking()
    {
        var path = await harness.WriteNoteAsync("saved.md", "on disk");
        await WriteCopyAsync(null, "# Oldest", minutesAgo: 10);
        await WriteCopyAsync(path, "no heading", minutesAgo: 5);
        await WriteCopyAsync(null, "# Newest");

        var recovery = await StartWithCopiesAsync();

        Assert.Empty(harness.Answers.Shown);
        Assert.Equal(recovery, Workspace.ActiveTab);
        Assert.Equal(["Recovery"], TabTitles);
        Assert.Equal(["Newest", "saved", "Oldest"], Workspace.RecoveryCopies.Select(Workspace.RecoveryCopyTitle));
        Assert.Empty(harness.OpenNotes.All);
    }

    [Fact]
    public async Task RestoringACopy_OpensItAfterTheRecoveryTab_WhichClosesOnceItsEmpty()
    {
        var path = await harness.WriteNoteAsync("saved.md", "on disk");
        File.SetLastWriteTimeUtc(path, harness.Clock.Now.AddHours(-1).UtcDateTime);
        await WriteCopyAsync(path, "# Saved Copy");
        await WriteCopyAsync(null, "lost work", minutesAgo: 5);
        var recovery = await StartWithCopiesAsync();

        await Workspace.RestoreAsync(Workspace.RecoveryCopies[0], recovery);

        Assert.Equal(["Recovery", "Saved Copy"], TabTitles);
        Assert.Equal(path, harness.Note.NotePath);
        Assert.True(harness.Note.IsDirty);
        Assert.Equal("● Saved Copy — Bugadillo", harness.Window.Title);
        Assert.Single(Workspace.RecoveryCopies);

        await Workspace.RestoreAsync(Workspace.RecoveryCopies[0], recovery);

        Assert.Equal(["Untitled", "Saved Copy"], TabTitles);
        Assert.Null(harness.Note.NotePath);
        Assert.True(harness.Note.Text.IsDirty);
        Assert.Equal(4, FilesLeft);

        await Workspace.AllTabs.Last().Document!.SaveAsync();
        Assert.Equal(2, FilesLeft);
    }

    [Fact]
    public async Task RestoreAll_OpensEveryCopyInListOrder_AndClosesTheTab()
    {
        await WriteCopyAsync(null, "# Third", minutesAgo: 2);
        await WriteCopyAsync(null, "# Second", minutesAgo: 1);
        await WriteCopyAsync(null, "# First");
        var recovery = await StartWithCopiesAsync();

        await Workspace.RestoreAllAsync(recovery);

        Assert.Equal(["First", "Second", "Third"], TabTitles);
        Assert.Equal("Third", Workspace.ActiveTab!.Title);
        Assert.Empty(Workspace.RecoveryCopies);
        Assert.Empty(harness.Answers.Shown);
    }

    [Fact]
    public async Task ACopyNoLongerListed_IsNotRestoredAgain()
    {
        await WriteCopyAsync(null, "# Copy");
        await WriteCopyAsync(null, "# Other", minutesAgo: 1);
        var recovery = await StartWithCopiesAsync();
        var copy = Workspace.RecoveryCopies[0];
        await Workspace.RestoreAsync(copy, recovery);

        await Workspace.RestoreAsync(copy, recovery);

        Assert.Equal(["Recovery", "Copy"], TabTitles);
    }

    [Fact]
    public async Task DiscardingACopy_DeletesItWithoutAsking_AndTheLastLeavesANewTabPage()
    {
        await WriteCopyAsync(null, "# Copy");
        var recovery = await StartWithCopiesAsync();

        await Workspace.DiscardAsync(Workspace.RecoveryCopies[0], recovery);

        Assert.Empty(harness.Answers.Shown);
        Assert.Equal(0, FilesLeft);
        Assert.Equal(TabKind.NewTab, Assert.Single(Workspace.AllTabs).Kind);
    }

    [Theory]
    [InlineData("delete", 0, false)]
    [InlineData("keep", 2, false)]
    [InlineData(null, 2, true)]
    public async Task ClosingTheRecoveryTab_AsksToDeleteOrKeepItsCopies(string? choice, int filesLeft, bool staysOpen)
    {
        await WriteCopyAsync(null, "# Copy");
        var recovery = await StartWithCopiesAsync();
        harness.Answers.Then(choice);

        Assert.Equal(!staysOpen, await Workspace.CloseAsync(recovery));

        Assert.Equal("What do you want to do with recovered files?", harness.Answers.Shown.Single().Title);
        Assert.Equal(filesLeft, FilesLeft);
        Assert.Equal(staysOpen, Workspace.AllTabs.Contains(recovery));
        Assert.Equal(staysOpen ? 1 : 0, Workspace.RecoveryCopies.Count);
    }

    [Fact]
    public async Task ClosingSeveralTabs_AsksAboutTheCopiesFirst_AndDeletesNothingIfTheNotesQuestionIsCancelled()
    {
        await WriteCopyAsync(null, "# Copy");
        await WriteCopyAsync(null, "# Restored", minutesAgo: 1);
        var recovery = await StartWithCopiesAsync();
        await Workspace.RestoreAsync(Workspace.RecoveryCopies[1], recovery);
        harness.Answers.Then("delete").Then(null);

        Assert.False(await Workspace.CloseAllAsync(recovery));

        Assert.Equal(["What do you want to do with recovered files?", "Unsaved Changes"], harness.Answers.Shown.Select(shown => shown.Title));
        Assert.Equal(4, FilesLeft);
        Assert.Single(Workspace.RecoveryCopies);

        harness.Answers.Then("delete").Then("dontSave");
        Assert.True(await Workspace.CloseAllAsync(recovery));
        Assert.Equal(0, FilesLeft);
    }

    [Fact]
    public async Task ClosingOtherTabs_DoesNotAskAboutCopies()
    {
        await WriteCopyAsync(null, "# Copy");
        var recovery = await StartWithCopiesAsync();
        Workspace.NewTab();

        Assert.True(await Workspace.CloseAsync(Workspace.ActiveTab!));
        Assert.True(await Workspace.CloseOthersAsync(recovery));

        Assert.Empty(harness.Answers.Shown);
        Assert.Single(Workspace.RecoveryCopies);
    }

    [Fact]
    public async Task ACopyOfAFileAlreadyOpen_IsRestoredAsAnUntitledNote()
    {
        var path = await harness.WriteNoteAsync("saved.md", "on disk");
        await WriteCopyAsync(path, "copy text");
        var recovery = await StartWithCopiesAsync();
        var opened = await harness.OpenAsync(path);

        await Workspace.RestoreAsync(Workspace.RecoveryCopies[0], recovery);

        Assert.NotSame(opened, harness.Note);
        Assert.Null(harness.Note.NotePath);
        Assert.Equal("copy text", harness.Note.Text.Text);
        Assert.Equal("on disk", opened.Text.Text);
        Assert.Equal(2, FilesLeft);
    }

    [Theory]
    [InlineData("save", "mine", true)]
    [InlineData(null, "on disk", false)]
    public async Task SavingAFileWhoseCopyIsListed_AlertsOnce_UnlessCancelled(string? choice, string onDisk, bool savedAgainWithoutAsking)
    {
        var path = await harness.WriteNoteAsync("saved.md", "on disk");
        await WriteCopyAsync(path, "copy text");
        await StartWithCopiesAsync();
        var note = await harness.OpenAsync(path);
        Type(note, "mine");
        harness.Answers.Then(choice);

        await note.SaveAsync();

        Assert.Equal("A Recovery Copy of This Note Has Other Changes", harness.Answers.Shown.Single().Title);
        Assert.Equal(onDisk, File.ReadAllText(path));
        Assert.Single(Workspace.RecoveryCopies);
        Assert.Equal(2, FilesLeft);

        Type(note, "mine again");
        await note.SaveAsync();
        Assert.Equal(savedAgainWithoutAsking ? 1 : 2, harness.Answers.Shown.Count);
    }

    [Fact]
    public async Task TheAlert_CanSaveAsInstead_AndAFileMatchingItsCopyDoesNotAlert()
    {
        var path = await harness.WriteNoteAsync("saved.md", "on disk");
        await WriteCopyAsync(path, "copy text");
        await StartWithCopiesAsync();
        var note = await harness.OpenAsync(path);
        var other = harness.Notes.File("other.md");
        harness.FileDialogs.SaveAnswers.Enqueue(other);
        harness.Answers.Then("saveAs");
        Type(note, "mine");

        Assert.True(await note.SaveAsync());

        Assert.Equal("on disk", File.ReadAllText(path));
        Assert.Equal("mine", File.ReadAllText(other));

        var copyMatch = await harness.OpenAsync(path);
        Type(copyMatch, "copy text");
        Assert.True(await copyMatch.SaveAsync());
        Assert.Single(harness.Answers.Shown);
    }

    [Fact]
    public async Task AutoSave_AlertsToo()
    {
        harness.Dispose();
        harness = await WorkspaceHarness.CreateAsync(new() { AutoSave = true });
        var path = await harness.WriteNoteAsync("saved.md", "on disk");
        await WriteCopyAsync(path, "copy text");
        await StartWithCopiesAsync();
        var note = await harness.OpenAsync(path);
        Type(note, "mine");

        await harness.PauseAsync(note);

        Assert.Equal("A Recovery Copy of This Note Has Other Changes", harness.Answers.Shown.Single().Title);
        Assert.Equal("on disk", File.ReadAllText(path));
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(-1, false)]
    public async Task SavingARestoredCopy_AlertsOnce_IfItsFileWasSavedAfterTheCopy(int fileMinutesAfterCopy, bool alerts)
    {
        var path = await harness.WriteNoteAsync("saved.md", "on disk");
        await WriteCopyAsync(path, "copy text", minutesAgo: 60);
        File.SetLastWriteTimeUtc(path, harness.Clock.Now.AddMinutes(-60 + fileMinutesAfterCopy).UtcDateTime);
        var recovery = await StartWithCopiesAsync();
        await Workspace.RestoreAsync(Workspace.RecoveryCopies[0], recovery);
        harness.Answers.Then("save");

        Assert.True(await harness.Note.SaveAsync());

        Assert.Equal("copy text", File.ReadAllText(path));
        Assert.Equal(alerts ? ["The File Changed After This Recovery Copy"] : [], harness.Answers.Shown.Select(shown => shown.Title));
        Type(harness.Note, "more");
        Assert.True(await harness.Note.SaveAsync());
        Assert.Equal(alerts ? 1 : 0, harness.Answers.Shown.Count);
    }

    [Fact]
    public async Task TheRecoveryTab_CantBeSplitOrMoved()
    {
        await WriteCopyAsync(null, "# Copy");
        var recovery = await StartWithCopiesAsync();
        Workspace.NewTab();

        Assert.False(Workspace.CanSplit(recovery));
        Assert.False(Workspace.CanMoveToNewWindow(recovery));
        Workspace.Split(recovery, SplitSide.Right);
        Assert.Single(Workspace.Groups);
    }

    [Fact]
    public async Task ACopyWhoseFileCantBeRead_StaysListed()
    {
        var path = await harness.WriteNoteAsync("saved.md", "on disk");
        await WriteCopyAsync(path, "copy text");
        var recovery = await StartWithCopiesAsync();
        harness.Answers.Then("ok");

        using (File.Open(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            await Workspace.RestoreAllAsync(recovery);
        }

        Assert.Equal("Couldn't Restore", harness.Answers.Shown.Single().Title);
        Assert.Single(Workspace.RecoveryCopies);
        Assert.Empty(harness.OpenNotes.All);
        Assert.Equal(["Recovery"], TabTitles);
    }

    [Fact]
    public async Task ACopyThatCantBeDeleted_StaysListed()
    {
        await WriteCopyAsync(null, "# Copy");
        var recovery = await StartWithCopiesAsync();
        harness.Answers.Then("ok");

        using (File.Open(Directory.GetFiles(harness.RecoveryFolder, "*.md").Single(), FileMode.Open, FileAccess.Read, FileShare.None))
        {
            await Workspace.DiscardAsync(Workspace.RecoveryCopies[0], recovery);
        }

        Assert.Equal("Couldn't Discard", harness.Answers.Shown.Single().Title);
        Assert.Single(Workspace.RecoveryCopies);
        Assert.Equal(recovery, Workspace.ActiveTab);
    }

    [Fact]
    public async Task UnreadableRecoveryCopies_AreSkipped()
    {
        Directory.CreateDirectory(harness.AppData.Path);
        File.WriteAllText(harness.RecoveryFolder, "not a folder");

        await harness.StartAsync();

        Assert.Equal(TabKind.NewTab, Assert.Single(Workspace.AllTabs).Kind);
    }

    [Fact]
    public async Task OnlyTheFirstWindow_ListsCopies()
    {
        await WriteCopyAsync(null, "# Copy");
        await StartWithCopiesAsync();
        using var second = harness.OpenAnotherWindow();

        await second.StartAsync();

        Assert.Equal(TabKind.NewTab, Assert.Single(second.Workspace.AllTabs).Kind);
    }
}
