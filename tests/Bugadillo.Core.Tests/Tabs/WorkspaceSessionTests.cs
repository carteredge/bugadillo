using System.Text;
using Bugadillo.Core.Projects;
using Bugadillo.Core.Files;
using Bugadillo.Core.Hosting;
using Bugadillo.Core.Sessions;
using Bugadillo.Core.Settings;
using Bugadillo.Core.Tabs;
using Bugadillo.Tests.Fakes;
using static Bugadillo.Tests.Fakes.WorkspaceHarness;

namespace Bugadillo.Core.Tests.Tabs;

public sealed class WorkspaceSessionTests : IAsyncLifetime
{
    private static readonly TabPlacement Placement = new(3, 5, 7, IsPreview: false, 0);

    private readonly List<WorkspaceHarness> harnesses = [];
    private readonly TemporaryFolder folder = new();

    public Task InitializeAsync() => Task.CompletedTask;

    public Task DisposeAsync()
    {
        foreach (var harness in Enumerable.Reverse(harnesses))
        {
            harness.Dispose();
        }

        folder.Dispose();
        return Task.CompletedTask;
    }

    private async Task<WorkspaceHarness> CreateAsync(SavedSession? session = null)
    {
        var harness = await WorkspaceHarness.CreateAsync(session: session);
        harnesses.Add(harness);
        return harness;
    }

    private WorkspaceHarness Another(WorkspaceHarness first)
    {
        var harness = first.OpenAnotherWindow();
        harnesses.Add(harness);
        return harness;
    }

    private async Task<string> NoteAsync(string name, string text)
    {
        var path = folder.File(name);
        await File.WriteAllTextAsync(path, text, new UTF8Encoding(false));
        return path;
    }

    private static SavedWindow Window(SavedNode layout, int activeGroup = 0) => new(layout, activeGroup);

    private static SavedGroup Group(int active, params SavedTab[] tabs) => new(tabs, active);

    private static SavedTab Note(string? path, string? recoveryId = null, bool pinned = false, TabPlacement? placement = null) =>
        new(TabKind.Note, path, recoveryId, pinned, placement);

    // Reopens a one-window session and returns its harness.
    private async Task<WorkspaceHarness> ReopenAsync(SavedSession session, Func<WorkspaceHarness, Task>? beforeStart = null)
    {
        var harness = await CreateAsync(session);
        if (beforeStart is not null)
        {
            await beforeStart(harness);
        }

        var windows = harness.Restore.TakeWindows();
        await harness.StartAsync(restored: windows[0]);
        return harness;
    }

    private static string[] Titles(TabGroup group) => group.Tabs.Select(tab => tab.Title).ToArray();

    [Fact]
    public async Task AWindowIsRecorded_WithItsLayoutTabsPinsActiveTabsAndPlace()
    {
        var harness = await CreateAsync();
        harness.Projects.Add(folder.Path);
        harness.Window.Frame = new WindowFrame(1, 2, 300, 400, IsMaximized: false);
        harness.Window.DesktopId = "desktop";
        await harness.StartAsync();
        var workspace = harness.Workspace;
        var a = await harness.OpenAsync(await NoteAsync("a.md", "# A"));
        var aTab = workspace.ActiveTab!;
        await harness.OpenAsync(await NoteAsync("b.md", "# B"));
        var bTab = workspace.ActiveTab!;
        workspace.NewNote();
        var untitled = harness.Note;
        Type(untitled, "draft");
        workspace.SetPinned(aTab, true);
        await workspace.ShowProjectSettingsAsync(aTab);
        workspace.Activate(bTab);
        workspace.Split(bTab, SplitSide.Right);
        aTab.Placement = new TabPlacement(0, 0, 0, false, 0);
        workspace.ReadPlacement = tab => Task.FromResult(tab == aTab ? Placement : null);

        var kept = await workspace.CaptureAsync(keepUnsaved: true);
        var saved = workspace.Capture(keepUnsaved: false);

        var split = Assert.IsType<SavedSplit>(kept.Layout);
        Assert.Equal(SplitOrientation.Row, split.Orientation);
        Assert.Equal([0.5, 0.5], split.Sizes);
        var left = Assert.IsType<SavedGroup>(split.Children[0]);
        Assert.Equal(
            [Note(a.NotePath, a.RecoveryId, pinned: true, Placement), new SavedTab(TabKind.ProjectSettings, ProjectFile.In(folder.Path)), Note(bTab.Document!.NotePath, bTab.Document.RecoveryId), Note(null, untitled.RecoveryId)],
            left.Tabs);
        Assert.Equal(2, left.ActiveTab);
        Assert.Equal(Note(bTab.Document.NotePath, bTab.Document.RecoveryId), Assert.Single(Assert.IsType<SavedGroup>(split.Children[1]).Tabs));
        Assert.Equal((1, new WindowFrame(1, 2, 300, 400, false), "desktop"), (kept.ActiveGroup, kept.Frame, kept.DesktopId));

        var savedLeft = Assert.IsType<SavedGroup>(Assert.IsType<SavedSplit>(saved.Layout).Children[0]);
        Assert.Equal([Note(a.NotePath, pinned: true, placement: Placement), new SavedTab(TabKind.ProjectSettings, ProjectFile.In(folder.Path)), Note(bTab.Document.NotePath)], savedLeft.Tabs);
    }

    [Fact]
    public async Task TheRecoveryTab_AndAnActiveTabThatIsntKept_ArentRecorded()
    {
        var harness = await CreateAsync();
        await new RecoveryStore(harness.RecoveryFolder).WriteAsync(RecoveryKey.For(null), "lost", harness.Clock.Now);
        await harness.StartAsync();
        harness.Workspace.NewNote();
        var untitled = harness.Workspace.ActiveTab!;
        harness.Workspace.NewTab();
        harness.Workspace.Activate(untitled);
        harness.Workspace.ReadPlacement = _ => Task.FromResult<TabPlacement?>(null);

        var saved = Assert.IsType<SavedGroup>((await harness.Workspace.CaptureAsync(keepUnsaved: false)).Layout);

        Assert.Equal([new SavedTab(TabKind.NewTab)], saved.Tabs);
        Assert.Equal(-1, saved.ActiveTab);
    }

    [Fact]
    public async Task AWindowReopens_WithItsLayoutTabsPinsPlacesAndActiveTabs_WithoutTouchingRecentFiles()
    {
        var a = await NoteAsync("a.md", "# A");
        var b = await NoteAsync("b.md", "# B");
        var session = new SavedSession([Window(new SavedSplit(SplitOrientation.Row,
        [
            Group(2, Note(a, pinned: true, placement: Placement), new SavedTab(TabKind.ProjectSettings, a), Note(b), new SavedTab(TabKind.NewTab), new SavedTab(TabKind.Recovery)),
            Group(0, Note(b)),
        ], [0.3, 0.7]), activeGroup: 1)]);

        var harness = await ReopenAsync(session, created =>
        {
            created.Projects.Add(folder.Path);
            return Task.CompletedTask;
        });

        var workspace = harness.Workspace;
        Assert.Equal(2, workspace.Groups.Count);
        var (left, right) = (workspace.Groups[0], workspace.Groups[1]);
        Assert.Equal(["A", "Project Settings", "B", "New Tab"], Titles(left));
        Assert.True(left.Tabs[0].IsPinned);
        Assert.Equal(Placement, left.Tabs[0].StartPlacement);
        Assert.Equal(Placement, left.Tabs[0].Placement);
        Assert.True(left.Tabs[1].Document!.IsProjectSettings);
        Assert.Equal(left.Tabs[2], left.Active);
        Assert.Equal(right.Tabs[0], workspace.ActiveTab);
        Assert.Same(left.Tabs[2].Document, right.Tabs[0].Document);
        Assert.Equal(2, harness.OpenNotes.HolderCount(right.Tabs[0].Document!));
        Assert.Equal([0.3, 0.7], workspace.Layout.GroupBounds().Select(entry => Math.Round(entry.Bounds.Width, 6)));
        Assert.Empty(harness.Answers.Shown);
        Assert.Empty(workspace.RecentFiles);
        Assert.Equal("B — Bugadillo", harness.Window.Title);
    }

    [Fact]
    public async Task WindowsReopenTogether_SharingTheirNotes_AndOnlyTheFirstShowsWhatsLeftOver()
    {
        var a = await NoteAsync("a.md", "# A");
        var session = new SavedSession(
        [
            Window(Group(0, Note(a, "a-copy"), Note(null, "untitled"))),
            Window(Group(1, Note(a, "a-copy"), Note(null, "untitled"), Note(folder.File("gone.md")))),
        ]);
        var first = await CreateAsync(session);
        var store = new RecoveryStore(first.RecoveryFolder);
        await store.WriteAsync(new RecoveryKey(null, "untitled"), "# Draft", first.Clock.Now);
        await store.WriteAsync(new RecoveryKey(null, "older"), "# Older", first.Clock.Now.AddDays(-1));
        var windows = first.Restore.TakeWindows();
        var second = Another(first);

        var firstStarting = first.StartAsync(restored: windows[0]);
        await second.StartAsync(restored: windows[1]);
        await firstStarting;

        Assert.Same(first.Workspace.Groups[0].Tabs[0].Document, second.Workspace.Groups[0].Tabs[0].Document);
        var draft = first.Workspace.Groups[0].Tabs[1].Document!;
        Assert.Same(draft, second.Workspace.Groups[0].Tabs[1].Document);
        Assert.Equal(("Draft", true, 2), (draft.Title, draft.IsDirty, first.OpenNotes.HolderCount(draft)));
        Assert.Equal(["A", "Draft", "Recovery"], Titles(first.Workspace.Groups[0]));
        Assert.Equal(TabKind.Recovery, first.Workspace.ActiveTab!.Kind);
        Assert.Equal(["Older"], first.Workspace.RecoveryCopies.Select(first.Workspace.RecoveryCopyTitle));
        Assert.Equal(["A", "Draft"], Titles(second.Workspace.Groups[0]));
        Assert.Equal("Draft", second.Workspace.ActiveTab!.Title);
        var missing = Assert.Single(first.Answers.Shown);
        Assert.Equal("Some Files Couldn't Be Reopened", missing.Title);
        Assert.Equal([folder.File("gone.md")], missing.ListItems);
        Assert.Empty(second.Answers.Shown);
    }

    [Fact]
    public async Task AfterACrash_ATabsUnsavedChangesComeBackInPlace()
    {
        var a = await NoteAsync("a.md", "# A");
        File.SetLastWriteTimeUtc(a, DateTime.UtcNow.AddHours(-1));
        var session = new SavedSession([Window(Group(0, Note(a, "a-copy"), Note(null, "never-written")))]);

        var harness = await ReopenAsync(session, async created =>
            await new RecoveryStore(created.RecoveryFolder).WriteAsync(new RecoveryKey(a, "a-copy"), "# A\n\nmore", DateTimeOffset.UtcNow));

        var note = Assert.Single(harness.Workspace.AllTabs).Document!;
        Assert.Equal(("# A\n\nmore", true, a), (note.Text.Text, note.IsDirty, note.NotePath));
        Assert.Equal("a-copy", note.RecoveryId);
        Assert.Empty(harness.Workspace.RecoveryCopies);
        Assert.Empty(harness.Answers.Shown);
    }

    [Fact]
    public async Task ANoteWhoseFileIsGone_ComesBackFromItsCopy_WithoutBeingReported()
    {
        var gone = folder.File("gone.md");
        var session = new SavedSession([Window(Group(0, Note(gone, "gone-copy")))]);

        var harness = await ReopenAsync(session, async created =>
            await new RecoveryStore(created.RecoveryFolder).WriteAsync(new RecoveryKey(gone, "gone-copy"), "# Kept", created.Clock.Now));

        Assert.Equal(("Kept", true), (harness.Note.Title, harness.Note.IsDirty));
        Assert.Empty(harness.Answers.Shown);
    }

    [Fact]
    public async Task AtExit_ANoteWhoseFileIsGone_IsKeptWithItsLastSavedText_AndComesBackCrossedOut()
    {
        var harness = await CreateAsync();
        await harness.StartAsync();
        var gone = await NoteAsync("gone.md", "# Gone");
        var note = await harness.OpenAsync(gone);
        harness.Answers.Then("ok");
        File.Delete(gone);
        harness.Watcher.Gone!();
        await harness.SettleAsync();
        Type(note, "# Gone\n\nedits");
        harness.Answers.Then("dontSave");

        Assert.True(await harness.Workspace.ConfirmExitAsync());

        var session = (await harness.SessionFile.ReadAsync()).Session!;
        var saved = ((SavedGroup)session.Windows.Single().Layout).Tabs.Single();
        Assert.Equal((gone, note.RecoveryId), (saved.Path, saved.RecoveryId));
        var copy = (await new RecoveryStore(harness.RecoveryFolder).AllAsync()).Single();
        Assert.Equal(("# Gone", true), (copy.Text, copy.IsUnedited));

        var reopened = await ReopenAsync(session, created => new RecoveryStore(created.RecoveryFolder).WriteAsync(copy));
        Assert.Equal(("# Gone", true, false), (reopened.Note.Text.Text, reopened.Note.IsMissing, reopened.Note.IsDirty));
        Assert.Empty(reopened.Workspace.RecoveryCopies);
        Assert.Empty(reopened.Answers.Shown);
    }

    [Fact]
    public async Task UneditedCopiesNoTabClaims_AreDiscardedAtStart_WhileUnsavedWorkIsListed()
    {
        var unedited = new RecoveryCopy(new RecoveryKey(folder.File("gone.md"), "unedited"), "# Gone", DateTimeOffset.UtcNow, IsUnedited: true);
        var edited = new RecoveryCopy(new RecoveryKey(folder.File("work.md"), "edited"), "# Work", DateTimeOffset.UtcNow);
        async Task WriteBothAsync(WorkspaceHarness created)
        {
            await new RecoveryStore(created.RecoveryFolder).WriteAsync(unedited);
            await new RecoveryStore(created.RecoveryFolder).WriteAsync(edited);
        }

        var restored = await ReopenAsync(new SavedSession([Window(Group(0, Note(null, "nothing")))]), WriteBothAsync);
        var started = await CreateAsync();
        await WriteBothAsync(started);
        await started.StartAsync();

        foreach (var harness in new[] { restored, started })
        {
            Assert.Equal("edited", Assert.Single(harness.Workspace.RecoveryCopies).Key.Id);
            Assert.Equal(2, Directory.GetFiles(harness.RecoveryFolder).Length);
        }

        var onlyUnedited = await CreateAsync();
        await new RecoveryStore(onlyUnedited.RecoveryFolder).WriteAsync(unedited);
        await onlyUnedited.StartAsync();
        Assert.Equal([TabKind.NewTab], onlyUnedited.Workspace.AllTabs.Select(tab => tab.Kind));
    }

    [Fact]
    public async Task ACopyWhoseFileCantBeRead_StaysListed()
    {
        var a = await NoteAsync("a.md", "# A");
        var session = new SavedSession([Window(Group(0, Note(a, "a-copy")))]);
        var harness = await CreateAsync(session);
        await new RecoveryStore(harness.RecoveryFolder).WriteAsync(new RecoveryKey(a, "a-copy"), "# Changed", harness.Clock.Now);
        var windows = harness.Restore.TakeWindows();
        await using (new FileStream(a, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            await harness.StartAsync(restored: windows[0]);
        }

        Assert.Equal([TabKind.NewTab, TabKind.Recovery], harness.Workspace.AllTabs.Select(tab => tab.Kind));
        Assert.Single(harness.Workspace.RecoveryCopies);
        Assert.Equal("Couldn't Open File", Assert.Single(harness.Answers.Shown).Title);
    }

    [Fact]
    public async Task MissingNotes_AreSkippedAndListed_AndEmptyGroupsAndSplitsCloseUp()
    {
        var notes = new List<string>();
        foreach (var name in new[] { "a", "b", "c", "d" })
        {
            notes.Add(await NoteAsync(name + ".md", "# " + name.ToUpperInvariant()));
        }

        var gone = folder.File("gone.md");
        var session = new SavedSession([Window(new SavedSplit(SplitOrientation.Row,
        [
            Group(0, Note(notes[0])),
            new SavedSplit(SplitOrientation.Column,
            [
                Group(0, Note(gone)),
                new SavedSplit(SplitOrientation.Row, [Group(0, Note(notes[1])), Group(0, Note(notes[2]))], [0.5, 0.5]),
            ], [0.5, 0.5]),
            Group(0, Note(notes[3]), Note(gone)),
        ], [0.2, 0.5, 0.3]), activeGroup: 9)]);

        var harness = await ReopenAsync(session);

        var workspace = harness.Workspace;
        Assert.Equal(["A", "B", "C", "D"], workspace.Groups.Select(group => Assert.Single(group.Tabs).Title));
        Assert.IsType<LayoutSplit>(workspace.Layout.Root);
        Assert.Equal([0.2, 0.25, 0.25, 0.3], workspace.Layout.GroupBounds().Select(entry => Math.Round(entry.Bounds.Width, 6)));
        Assert.Equal("D", workspace.ActiveTab!.Title);
        var missing = Assert.Single(harness.Answers.Shown);
        Assert.Equal([gone], missing.ListItems);
    }

    [Fact]
    public async Task ASplitWithoutSizes_SharesItsSpaceEvenly()
    {
        var a = await NoteAsync("a.md", "# A");
        var b = await NoteAsync("b.md", "# B");
        var session = new SavedSession([Window(new SavedSplit(SplitOrientation.Column, [Group(0, Note(a)), Group(0, Note(b))], []))]);

        var harness = await ReopenAsync(session);

        Assert.Equal([0.5, 0.5], harness.Workspace.Layout.GroupBounds().Select(entry => entry.Bounds.Height));
    }

    [Fact]
    public async Task WhenTheActiveTabIsGone_TheTabBeforeItIsShown()
    {
        var a = await NoteAsync("a.md", "# A");
        var b = await NoteAsync("b.md", "# B");
        var session = new SavedSession([Window(Group(2, Note(a), Note(b), Note(folder.File("gone.md"))))]);

        var harness = await ReopenAsync(session);

        Assert.Equal("B", harness.Workspace.ActiveTab!.Title);
    }

    [Fact]
    public async Task AWindowWithNothingLeft_ShowsANewTabPage()
    {
        var session = new SavedSession([Window(Group(0, Note(folder.File("gone.md")), Note(null, "nothing"), new SavedTab(TabKind.ProjectSettings, folder.File("gone.md"))))]);

        var harness = await ReopenAsync(session);

        Assert.Equal(TabKind.NewTab, Assert.Single(harness.Workspace.AllTabs).Kind);
        Assert.Single(harness.Answers.Shown);
    }

    [Fact]
    public async Task NothingIsRecorded_UntilEveryWindowHasReopened()
    {
        var session = new SavedSession([Window(Group(0, new SavedTab(TabKind.NewTab))), Window(Group(0, new SavedTab(TabKind.NewTab)))]);
        var first = await CreateAsync(session);
        var windows = first.Restore.TakeWindows();
        var firstStarting = first.StartAsync(restored: windows[0]);

        await first.Recorder.SaveAsync();
        Assert.False(File.Exists(first.SessionFile.Path));

        await Another(first).StartAsync(restored: windows[1]);
        await firstStarting;
        await first.Recorder.SaveAsync();

        Assert.Equal(2, (await first.SessionFile.ReadAsync()).Session!.Windows.Count);
    }

    [Fact]
    public async Task WhileTheAppRuns_EveryWindowIsRecorded_WithUnsavedWork()
    {
        var first = await CreateAsync();
        first.Restore.TakeWindows();
        await first.StartAsync();
        first.Workspace.NewNote();
        var second = Another(first);
        await second.StartAsync();

        await first.Recorder.SaveAsync();

        var session = (await first.SessionFile.ReadAsync()).Session!;
        Assert.Equal(2, session.Windows.Count);
        Assert.Equal(Note(null, first.Note.RecoveryId), Assert.Single(Assert.IsType<SavedGroup>(session.Windows[0].Layout).Tabs));
    }

    [Fact]
    public async Task ClosingAWindow_DropsItFromTheSession_UnlessItsTheLast()
    {
        var first = await CreateAsync();
        first.Restore.TakeWindows();
        await first.StartAsync();
        var second = Another(first);
        await second.StartAsync();

        Assert.True(await second.Workspace.ConfirmCloseAsync());
        Assert.False(first.Recorder.IsEnded);
        second.Workspace.Dispose();
        await first.Recorder.SaveAsync();
        Assert.Single((await first.SessionFile.ReadAsync()).Session!.Windows);

        var a = await first.OpenAsync(await NoteAsync("a.md", "# A"));
        first.Workspace.NewNote();
        Type(first.Note, "unsaved");
        first.Answers.Then("dontSave");
        Assert.True(await first.Workspace.ConfirmCloseAsync());

        Assert.True(first.Recorder.IsEnded);
        var kept = Assert.IsType<SavedGroup>(Assert.Single((await first.SessionFile.ReadAsync()).Session!.Windows).Layout);
        Assert.Equal([Note(a.NotePath)], kept.Tabs);
    }

    [Fact]
    public async Task AfterTheSessionEnds_NothingMoreIsRecorded()
    {
        var harness = await CreateAsync();
        harness.Restore.TakeWindows();
        await harness.StartAsync();
        await harness.Recorder.EndAsync();
        File.Delete(harness.SessionFile.Path);

        await harness.Recorder.SaveAsync();
        await harness.Recorder.EndAsync();
        harness.Recorder.RequestSave();
        harness.Recorder.EndNow(TimeSpan.FromSeconds(5));
        harness.Workspace.Dispose();

        Assert.False(File.Exists(harness.SessionFile.Path));
    }

    [Theory]
    [InlineData("cancel", false)]
    [InlineData("dontSave", true)]
    public async Task Exit_EndsTheSession_UnlessItsCanceled(string answer, bool ends)
    {
        var harness = await CreateAsync();
        await harness.StartAsync();
        harness.Workspace.NewNote();
        Type(harness.Note, "unsaved");
        harness.Answers.Then(answer);

        Assert.Equal(ends, await harness.Workspace.ConfirmExitAsync());

        Assert.Equal(ends, harness.Recorder.IsEnded);
        Assert.Equal(ends, File.Exists(harness.SessionFile.Path));
    }

    [Fact]
    public async Task ClosingAWindowCanceled_DoesntEndTheSession()
    {
        var harness = await CreateAsync();
        await harness.StartAsync();
        harness.Workspace.NewNote();
        Type(harness.Note, "unsaved");
        harness.Answers.Then("cancel");

        Assert.False(await harness.Workspace.ConfirmCloseAsync());

        Assert.False(harness.Recorder.IsEnded);
    }

    [Fact]
    public async Task WhenWindowsEndsTheSession_UnsavedChangesAndTheSessionAreWrittenAtOnce()
    {
        var harness = await CreateAsync();
        harness.Restore.TakeWindows();
        await harness.StartAsync();
        var a = await harness.OpenAsync(await NoteAsync("a.md", "# A"));
        Type(a, "# A changed");
        harness.Workspace.NewNote();
        Type(harness.Note, "# Draft");
        harness.Workspace.NewNote();

        harness.Recorder.EndNow(TimeSpan.FromSeconds(10));

        Assert.True(harness.Recorder.IsEnded);
        var copies = await new RecoveryStore(harness.RecoveryFolder).AllAsync();
        Assert.Equal(["# A changed", "# Draft"], copies.Select(copy => copy.Text).Order());
        var tabs = Assert.IsType<SavedGroup>(Assert.Single((await harness.SessionFile.ReadAsync()).Session!.Windows).Layout).Tabs;
        Assert.Equal(3, tabs.Count);
        Assert.Equal([a.RecoveryId], copies.Where(copy => copy.Key.NotePath is not null).Select(copy => copy.Key.Id));
        Assert.Equal(tabs.Select(tab => tab.RecoveryId).Take(2), copies.OrderBy(copy => copy.Key.NotePath is null).Select(copy => copy.Key.Id));
    }

    [Fact]
    public async Task WhenWindowsEndsTheSessionBeforeTheWritingIsDone_TheAppStillEnds()
    {
        var harness = await CreateAsync();
        await harness.StartAsync();
        harness.Workspace.NewNote();
        Type(harness.Note, "unsaved");

        harness.Recorder.EndNow(TimeSpan.Zero);

        Assert.True(harness.Recorder.IsEnded);
        for (var attempt = 0; attempt < 100 && !File.Exists(harness.SessionFile.Path); attempt++)
        {
            await Task.Delay(50);
        }

        Assert.True(File.Exists(harness.SessionFile.Path));
    }

    [Fact]
    public async Task ASessionThatCantBeWritten_IsLoggedAndTheAppGoesOn()
    {
        var harness = await CreateAsync();
        harness.Restore.TakeWindows();
        Directory.CreateDirectory(harness.SessionFile.Path);
        await harness.StartAsync();

        await harness.Recorder.SaveAsync();
        await harness.Recorder.EndAsync();

        Assert.True(harness.Recorder.IsEnded);
        Assert.True(Directory.Exists(harness.SessionFile.Path));
    }

    [Fact]
    public async Task WithRecoveryCopiesOff_WindowsEndingTheSession_WritesNoCopies()
    {
        var harness = await WorkspaceHarness.CreateAsync(new SavingSettings { RecoveryCopies = false });
        harnesses.Add(harness);
        await harness.StartAsync();
        harness.Workspace.NewNote();
        Type(harness.Note, "unsaved");

        harness.Recorder.EndNow(TimeSpan.FromSeconds(10));

        Assert.Empty(await new RecoveryStore(harness.RecoveryFolder).AllAsync());
    }
}
