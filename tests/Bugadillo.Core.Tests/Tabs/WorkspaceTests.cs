using Bugadillo.Core.Files;
using Bugadillo.Core.Tabs;
using Bugadillo.Tests.Fakes;
using static Bugadillo.Tests.Fakes.WorkspaceHarness;

namespace Bugadillo.Core.Tests.Tabs;

public sealed class WorkspaceTests : IAsyncLifetime
{
    private WorkspaceHarness harness = null!;

    private Workspace Workspace => harness.Workspace;

    private DialogAnswers Answers => harness.Answers;

    private IEnumerable<string> Titles => Workspace.Group.Tabs.Select(tab => tab.Title);

    public async Task InitializeAsync()
    {
        harness = await WorkspaceHarness.CreateAsync();
        await harness.StartAsync();
    }

    public Task DisposeAsync()
    {
        harness.Dispose();
        return Task.CompletedTask;
    }

    private async Task<Tab> OpenTabAsync(string name, string? text = null)
    {
        var path = await harness.WriteNoteAsync(name, text ?? $"# {Path.GetFileNameWithoutExtension(name)}");
        await harness.OpenAsync(path);
        return Workspace.ActiveTab!;
    }

    [Fact]
    public async Task AWindow_StartsWithANewTabPage_ThatANoteReplaces()
    {
        Assert.Equal([Tab.NewTabTitle], Titles);
        Assert.Equal("New Tab — Bugadillo", harness.Window.Title);
        Assert.Null(Workspace.ActiveNote);

        await OpenTabAsync("a.md");

        Assert.Equal(["a"], Titles);
        Assert.Equal("a — Bugadillo", harness.Window.Title);
    }

    [Fact]
    public async Task OpeningANote_AddsATabAfterTheActiveOne_OrSwitchesToItsTab()
    {
        var a = await OpenTabAsync("a.md");
        var b = await OpenTabAsync("b.md");
        Workspace.Activate(a);
        await OpenTabAsync("c.md");
        Assert.Equal(["a", "c", "b"], Titles);

        await harness.OpenAsync(b.Document!.NotePath!);

        Assert.Equal(b, Workspace.ActiveTab);
        Assert.Equal(3, Workspace.Group.Tabs.Count);
    }

    [Fact]
    public async Task NewNote_ReplacesTheNewTabPageItWasChosenFrom_OrAddsATab()
    {
        Workspace.NewNote(Workspace.ActiveTab);
        Assert.Equal([NoteTitle.Untitled], Titles);

        Workspace.NewNote();
        Assert.Equal(2, Workspace.Group.Tabs.Count);
        Assert.NotEqual(Workspace.Group.Tabs[0].Document, Workspace.Group.Tabs[1].Document);
    }

    [Fact]
    public async Task ARecentFileThatIsGone_IsRemovedWithAMessage()
    {
        var kept = await harness.WriteNoteAsync("kept.md", "kept");
        await harness.OpenAsync(kept);
        var gone = harness.Notes.File("gone.md");
        harness.UserData.State.SetList("recentFiles", [gone, kept]);
        Answers.Then("ok");

        await Workspace.OpenRecentFileAsync(gone);

        Assert.Equal("File Not Found", Answers.Shown.Single().Title);
        Assert.Equal([kept], Workspace.RecentFiles);
        Assert.Contains("recentFiles", await File.ReadAllTextAsync(Path.Combine(harness.AppData.Path, "state.yaml")));
    }

    [Fact]
    public async Task RemovedAndClearedRecentFiles_AreSaved_AndComeBackWhenOpenedAgain()
    {
        var first = await harness.WriteNoteAsync("first.md", "first");
        var second = await harness.WriteNoteAsync("second.md", "second");
        harness.UserData.State.SetList("recentFiles", [second, first]);
        var changes = 0;
        Workspace.Changed += () => changes++;

        await Workspace.RemoveRecentFileAsync(second);
        Assert.Equal([first], Workspace.RecentFiles);
        Assert.DoesNotContain("second.md", await File.ReadAllTextAsync(Path.Combine(harness.AppData.Path, "state.yaml")));

        await Workspace.ClearRecentFilesAsync();
        Assert.Empty(Workspace.RecentFiles);
        Assert.DoesNotContain("first.md", await File.ReadAllTextAsync(Path.Combine(harness.AppData.Path, "state.yaml")));
        Assert.Equal(2, changes);

        await Workspace.OpenAsync(second);
        Assert.Equal([second], Workspace.RecentFiles);
    }

    [Fact]
    public async Task OpenRecentFile_OpensIt_InPlaceOfANewTabPage()
    {
        var path = await harness.WriteNoteAsync("recent.md", "recent");

        await Workspace.OpenRecentFileAsync(path, Workspace.ActiveTab);

        Assert.Equal(["recent"], Titles);
        Assert.Equal("recent", harness.Note.Text.Text);
    }

    [Fact]
    public async Task AFileThatCantBeRead_IsReported_AndOpensNoTab()
    {
        var path = await harness.WriteNoteAsync("locked.md", "x");
        await using var locked = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None);
        Answers.Then("ok");

        Assert.False(await Workspace.OpenAsync(path));

        Assert.Equal("Couldn't Open File", Answers.Shown.Single().Title);
        Assert.Equal([Tab.NewTabTitle], Titles);
        Assert.Empty(harness.OpenNotes.All);
    }

    [Fact]
    public async Task ClosingTheActiveTab_ShowsTheLastUsedTab_AndTheLastTabLeavesANewTabPage()
    {
        var a = await OpenTabAsync("a.md");
        var b = await OpenTabAsync("b.md");
        var c = await OpenTabAsync("c.md");
        Workspace.Activate(a);
        Workspace.Activate(c);

        Assert.True(await Workspace.CloseAsync(c));
        Assert.Equal(a, Workspace.ActiveTab);

        await Workspace.CloseAsync(a);
        await Workspace.CloseAsync(b);
        Assert.Equal([Tab.NewTabTitle], Titles);
        Assert.Empty(harness.OpenNotes.All);
    }

    [Fact]
    public async Task ClosingAnUnsavedNote_Asks_AndCancelKeepsIt()
    {
        var tab = await OpenTabAsync("a.md");
        Type(tab.Document!, "draft");
        Answers.Then(null);

        Assert.False(await Workspace.CloseAsync(tab));

        Assert.Equal("Unsaved Changes", Answers.Shown.Single().Title);
        Assert.Contains(tab, Workspace.Group.Tabs);
    }

    [Fact]
    public async Task ClosingWithSave_SavesFirst_AndDontSaveDiscardsTheRecoveryCopy()
    {
        var saved = await OpenTabAsync("a.md");
        Type(saved.Document!, "kept");
        Answers.Then("save");
        await Workspace.CloseAsync(saved);
        Assert.Equal("kept", await File.ReadAllTextAsync(harness.Notes.File("a.md")));

        Workspace.NewNote();
        var draft = Workspace.ActiveTab!;
        Type(draft.Document!, "draft");
        await harness.PauseAsync(draft.Document!);
        Answers.Then("dontSave");
        await Workspace.CloseAsync(draft);
        Assert.Empty(Directory.GetFiles(harness.RecoveryFolder));
    }

    [Fact]
    public async Task ADuplicate_SharesTheNote_SoClosingOneOfThemDoesntAsk()
    {
        var tab = await OpenTabAsync("a.md");
        Workspace.Duplicate(tab);
        var copy = Workspace.ActiveTab!;
        Type(copy.Document!, "draft");

        Assert.Same(tab.Document, copy.Document);
        Assert.True(tab.IsDirty);
        Assert.True(await Workspace.CloseAsync(copy));
        Assert.Empty(Answers.Shown);
        Assert.Equal(1, harness.OpenNotes.HolderCount(tab.Document!));
    }

    [Fact]
    public async Task ClosingSeveralTabs_AsksOnceAboutEveryUnsavedNote()
    {
        var a = await OpenTabAsync("a.md");
        var b = await OpenTabAsync("b.md");
        await OpenTabAsync("c.md");
        Type(a.Document!, "draft a");
        Type(b.Document!, "draft b");
        Answers.Then(null).Then("save");

        Assert.False(await Workspace.CloseAllAsync());
        Assert.Equal(3, Workspace.Group.Tabs.Count);
        Assert.True(await Workspace.CloseAllAsync());

        var dialog = Answers.Shown[0];
        Assert.Equal(["a", "b"], dialog.ListItems);
        Assert.Equal(["Save All", "Don't Save", "Cancel"], dialog.Choices.Select(choice => choice.Label));
        Assert.Equal("draft a", await File.ReadAllTextAsync(harness.Notes.File("a.md")));
        Assert.Equal([Tab.NewTabTitle], Titles);
    }

    [Fact]
    public async Task ClosingSeveralTabs_StopsIfANoteCantBeSaved_AndDontSaveClosesAll()
    {
        Workspace.NewNote();
        Type(harness.Note, "untitled draft");
        Answers.Then("save");
        Assert.False(await Workspace.CloseAllAsync());

        Answers.Then("dontSave");
        Assert.True(await Workspace.CloseAllAsync());
        Assert.Equal([Tab.NewTabTitle], Titles);
    }

    [Fact]
    public async Task CloseOthers_LeftRight_AndUnpinned_CloseThoseTabs()
    {
        var a = await OpenTabAsync("a.md");
        var b = await OpenTabAsync("b.md");
        var c = await OpenTabAsync("c.md");
        var d = await OpenTabAsync("d.md");
        Workspace.SetPinned(c, true);

        await Workspace.CloseToTheRightAsync(a);
        Assert.Equal(["c", "a"], Titles);

        Workspace.Activate(a);
        await harness.OpenAsync(harness.Notes.File("b.md"));
        await harness.OpenAsync(harness.Notes.File("d.md"));
        await Workspace.CloseToTheLeftAsync(a);
        Assert.Equal(["a", "b", "d"], Titles);

        await Workspace.CloseOthersAsync(Workspace.Group.Tabs[1]);
        Assert.Equal(["b"], Titles);

        var pinned = await OpenTabAsync("e.md");
        Workspace.SetPinned(pinned, true);
        await Workspace.CloseUnpinnedAsync();
        Assert.Equal(["e"], Titles);
        Assert.NotEqual(b, d);
    }

    [Fact]
    public async Task PinnedTabs_StayFirst_AndDraggingKeepsEachKindInItsPlace()
    {
        var a = await OpenTabAsync("a.md");
        var b = await OpenTabAsync("b.md");
        var c = await OpenTabAsync("c.md");

        Workspace.SetPinned(c, true);
        Assert.Equal(["c", "a", "b"], Titles);
        Assert.True(c.IsPinned);

        Workspace.Move(a, 0);
        Assert.Equal(["c", "a", "b"], Titles);
        Workspace.Move(a, 5);
        Assert.Equal(["c", "b", "a"], Titles);

        Workspace.SetPinned(b, true);
        Workspace.Move(b, 0);
        Assert.Equal(["b", "c", "a"], Titles);

        Workspace.SetPinned(b, false);
        Assert.Equal(["c", "b", "a"], Titles);

        Workspace.Activate(c);
        await OpenTabAsync("d.md");
        Assert.Equal(["c", "d", "b", "a"], Titles);
    }

    [Fact]
    public async Task ReopenClosedTab_ReopensTheLastClosedNoteThatStillExists()
    {
        var a = await OpenTabAsync("a.md");
        var b = await OpenTabAsync("b.md");
        await Workspace.CloseAsync(a);
        await Workspace.CloseAsync(b);
        File.Delete(harness.Notes.File("b.md"));
        Assert.True(Workspace.CanReopenClosedTab);

        await Workspace.ReopenClosedTabAsync();
        Assert.Equal("a", Workspace.ActiveTab!.Title);

        await Workspace.ReopenClosedTabAsync();
        Assert.False(Workspace.CanReopenClosedTab);
        Assert.Equal("a", Workspace.ActiveTab!.Title);
    }

    [Fact]
    public async Task ProjectSettings_OpensOncePerProject_AndClosesWithItsLastNoteTab()
    {
        var a = await OpenTabAsync("a.md");
        var b = await OpenTabAsync("b.md");

        Workspace.ShowProjectSettings(a);
        var settings = Workspace.ActiveTab!;
        Assert.Equal(TabKind.ProjectSettings, settings.Kind);
        Workspace.ShowProjectSettings(b);
        Assert.Equal(settings, Workspace.ActiveTab);
        Assert.Equal(["a", Tab.ProjectSettingsTitle, "b"], Titles);

        await Workspace.CloseAsync(settings);
        await Workspace.ReopenClosedTabAsync();
        Assert.Equal(TabKind.ProjectSettings, Workspace.ActiveTab!.Kind);

        await Workspace.CloseAsync(Workspace.Group.Tabs.First(tab => tab.IsNote && tab.Document == Workspace.ActiveTab.Document));
        Assert.DoesNotContain(Workspace.Group.Tabs, tab => tab.Kind == TabKind.ProjectSettings);
        Workspace.ShowProjectSettings(Workspace.Group.Tabs[0]);
        Workspace.ShowProjectSettings(settings);
        Assert.Equal(TabKind.ProjectSettings, Workspace.ActiveTab!.Kind);
    }

    [Fact]
    public async Task CtrlTab_GoesThroughRecentTabs_AndReleasingCtrlSettlesOnOne()
    {
        var a = await OpenTabAsync("a.md");
        var b = await OpenTabAsync("b.md");
        var c = await OpenTabAsync("c.md");

        Workspace.CycleRecent(forward: true);
        Assert.Equal(b, Workspace.ActiveTab);
        Workspace.CycleRecent(forward: true);
        Assert.Equal(a, Workspace.ActiveTab);
        Workspace.CycleRecent(forward: false);
        Workspace.CycleRecent(forward: false);
        Workspace.CycleRecent(forward: false);
        Assert.Equal(a, Workspace.ActiveTab);
        Workspace.EndCycle();

        Workspace.CycleRecent(forward: true);
        Assert.Equal(c, Workspace.ActiveTab);
        Workspace.EndCycle();
        Workspace.EndCycle();
        Assert.Equal([c, a, b], Workspace.Group.Recent);
    }

    [Fact]
    public async Task CtrlPageUpAndDown_GoThroughTabsInOrder_WrappingAround()
    {
        Workspace.ActivateNeighbor(next: true);
        Workspace.CycleRecent(forward: true);
        var a = await OpenTabAsync("a.md");
        var b = await OpenTabAsync("b.md");

        Workspace.ActivateNeighbor(next: true);
        Assert.Equal(a, Workspace.ActiveTab);
        Workspace.ActivateNeighbor(next: false);
        Assert.Equal(b, Workspace.ActiveTab);
    }

    [Fact]
    public async Task SaveAll_SavesEveryUnsavedNoteInTheWindow()
    {
        var a = await OpenTabAsync("a.md");
        var b = await OpenTabAsync("b.md");
        Type(a.Document!, "new a");
        Type(b.Document!, "new b");

        Assert.True(await Workspace.SaveAllAsync());

        Assert.Equal("new a", await File.ReadAllTextAsync(harness.Notes.File("a.md")));
        Assert.Equal("new b", await File.ReadAllTextAsync(harness.Notes.File("b.md")));
        Workspace.NewNote();
        Type(harness.Note, "untitled");
        Assert.False(await Workspace.SaveAllAsync());
    }

    [Fact]
    public async Task ClosingTheWindow_AsksAboutItsUnsavedNotes()
    {
        var a = await OpenTabAsync("a.md");
        Type(a.Document!, "draft");
        Answers.Then(null);

        Assert.False(await harness.Window.ConfirmClose!());
        Assert.Equal(["a"], Answers.Shown.Single().ListItems);
    }

    [Fact]
    public async Task AnotherWindow_SharesOpenNotes_SoClosingOneWindowsTabDoesntAsk()
    {
        var tab = await OpenTabAsync("a.md");
        using var second = harness.OpenAnotherWindow();
        await second.StartAsync();
        await second.Workspace.OpenAsync(tab.Document!.NotePath!);
        Type(second.Note, "shared edit");

        Assert.Same(tab.Document, second.Note);
        Assert.True(await Workspace.CloseAsync(tab));
        Assert.Empty(Answers.Shown);
        Assert.True(await second.Workspace.ConfirmCloseAsync() is false);
    }

    [Fact]
    public async Task DroppedFiles_InsertRelativeLinks_InTheActiveNote()
    {
        var tab = await OpenTabAsync("note.md");

        harness.Drops.Drop(harness.Notes.File("photo.png"), harness.Notes.File("doc.pdf"));
        await harness.SettleAsync();

        Assert.Equal((tab, "![photo](photo.png)\n[doc.pdf](doc.pdf)"), harness.Inserted.Single());
    }

    [Fact]
    public async Task DroppingOntoAnUntitledNote_OffersToSaveItFirst_AndOntoAPageDoesNothing()
    {
        harness.Drops.Drop(harness.Notes.File("doc.pdf"));
        await harness.SettleAsync();
        Assert.Empty(harness.Answers.Shown);

        Workspace.NewNote(Workspace.ActiveTab);
        Answers.Then(null);
        harness.Drops.Drop(harness.Notes.File("doc.pdf"));
        await harness.SettleAsync();
        Assert.Empty(harness.Inserted);
        Assert.Equal("Save the Note", Answers.Shown.Single().Title);

        harness.FileDialogs.SaveAnswers.Enqueue(harness.Notes.File("new.md"));
        Answers.Then("saveFirst");
        harness.Drops.Drop(harness.Notes.File("doc.pdf"));
        await harness.SettleAsync();
        Assert.Equal("[doc.pdf](doc.pdf)", harness.Inserted.Single().Text);
        Assert.Equal(harness.Notes.File("new.md"), harness.Note.NotePath);
    }

    [Fact]
    public async Task Dispose_StopsListening_AndLetsGoOfItsNotes()
    {
        await OpenTabAsync("a.md");

        Workspace.Dispose();
        harness.Drops.Drop(harness.Notes.File("a.txt"));
        harness.Window.Deactivate();

        Assert.Null(harness.Window.ConfirmClose);
        Assert.Empty(harness.Inserted);
        Assert.Empty(harness.OpenNotes.All);
    }
}

public sealed class WorkspaceRecoveryTests : IDisposable
{
    private readonly List<WorkspaceHarness> harnesses = [];

    public void Dispose()
    {
        foreach (var harness in harnesses)
        {
            harness.Dispose();
        }
    }

    private async Task<WorkspaceHarness> CreateAsync()
    {
        var harness = await WorkspaceHarness.CreateAsync();
        harnesses.Add(harness);
        return harness;
    }

    [Fact]
    public async Task AfterACrash_TheNewestRecoveryCopyCanBeRestored()
    {
        var harness = await CreateAsync();
        var path = await harness.WriteNoteAsync("note.md", "on disk");
        var store = new RecoveryStore(harness.RecoveryFolder);
        await store.WriteAsync(RecoveryKey.ForUntitled(), "older", harness.Clock.Now.AddMinutes(-5));
        await store.WriteAsync(RecoveryKey.ForNote(path), "# Newer", harness.Clock.Now);
        harness.Answers.Then("restore");

        await harness.StartAsync();

        Assert.Equal("Recover Unsaved Work", harness.Answers.Shown.Single().Title);
        Assert.Equal("# Newer", harness.Note.Text.Text);
        Assert.Equal(path, harness.Note.NotePath);
        Assert.True(harness.Note.IsDirty);
        Assert.Equal("● Newer — Bugadillo", harness.Window.Title);
        Assert.Equal(4, Directory.GetFiles(harness.RecoveryFolder).Length);

        await harness.Note.SaveAsync();
        Assert.Equal(2, Directory.GetFiles(harness.RecoveryFolder).Length);
    }

    [Fact]
    public async Task ARestoredUntitledCopy_IsUnsaved()
    {
        var harness = await CreateAsync();
        await new RecoveryStore(harness.RecoveryFolder).WriteAsync(RecoveryKey.ForUntitled(), "lost work", harness.Clock.Now);
        harness.Answers.Then("restore");

        await harness.StartAsync();

        Assert.Null(harness.Note.NotePath);
        Assert.True(harness.Note.IsDirty);
        Assert.True(harness.Note.Text.IsDirty);
    }

    [Theory]
    [InlineData("discard", 0)]
    [InlineData(null, 2)]
    public async Task ARecoveryCopy_CanBeDiscarded_OrLeftForLater(string? choice, int filesLeft)
    {
        var harness = await CreateAsync();
        await new RecoveryStore(harness.RecoveryFolder).WriteAsync(RecoveryKey.ForUntitled(), "lost work", harness.Clock.Now);
        harness.Answers.Then(choice);

        await harness.StartAsync();

        Assert.Equal(TabKind.NewTab, harness.Workspace.ActiveTab!.Kind);
        Assert.Equal(filesLeft, Directory.GetFiles(harness.RecoveryFolder).Length);
        Assert.Empty(harness.OpenNotes.All);
    }

    [Fact]
    public async Task UnreadableRecoveryCopies_AreSkipped()
    {
        var harness = await CreateAsync();
        Directory.CreateDirectory(harness.AppData.Path);
        File.WriteAllText(harness.RecoveryFolder, "not a folder");

        await harness.StartAsync();

        Assert.Equal(TabKind.NewTab, harness.Workspace.ActiveTab!.Kind);
    }
}
