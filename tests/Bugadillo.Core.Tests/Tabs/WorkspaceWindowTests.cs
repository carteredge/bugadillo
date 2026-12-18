using Bugadillo.Core.Tabs;
using Bugadillo.Tests.Fakes;
using static Bugadillo.Tests.Fakes.WorkspaceHarness;

namespace Bugadillo.Core.Tests.Tabs;

public sealed class WorkspaceWindowTests : IAsyncLifetime
{
    private static readonly TabPlacement Placement = new(Anchor: 3, Head: 5, Top: 2, IsPreview: true, PreviewScrollTop: 40);

    private WorkspaceHarness harness = null!;

    private Workspace Workspace => harness.Workspace;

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

    private async Task<Tab> OpenTabAsync(WorkspaceHarness window, string name)
    {
        var path = window.Notes.File(name);
        if (!File.Exists(path))
        {
            await harness.WriteNoteAsync(name, $"# {Path.GetFileNameWithoutExtension(name)}");
        }

        await window.OpenAsync(path);
        return window.Workspace.ActiveTab!;
    }

    private async Task<WorkspaceHarness> StartAnotherWindowAsync(MovedTab? movedTab = null)
    {
        var second = harness.OpenAnotherWindow();
        await second.StartAsync(movedTab);
        return second;
    }

    [Fact]
    public void NewWindow_AsksTheHostForAnEmptyWindow()
    {
        Workspace.NewWindow();

        Assert.Equal([null], harness.Opener.Opened);
    }

    [Fact]
    public async Task AnotherWindow_StartsWithANewTabPage_WithoutOfferingRecovery()
    {
        using var second = await StartAnotherWindowAsync();

        Assert.Equal(TabKind.NewTab, second.Workspace.ActiveTab!.Kind);
        Assert.Empty(second.Answers.Shown);
        Assert.Equal([Workspace, second.Workspace], harness.OpenWindows.All);
    }

    [Fact]
    public async Task MovingANoteTab_TakesItOutOfThisWindow_KeepingItsNoteOpenForTheNewOne()
    {
        var a = await OpenTabAsync(harness, "a.md");
        await OpenTabAsync(harness, "b.md");
        Type(a.Document!, "unsaved");

        Workspace.MoveToNewWindow(a, Placement);

        Assert.DoesNotContain(a, Workspace.AllTabs);
        Assert.False(Workspace.CanReopenClosedTab);
        var moved = harness.Opener.Opened.Single()!;
        Assert.Equal(new MovedTab(TabKind.Note, a.Document, IsPinned: false, Placement), moved);
        Assert.Equal(1, harness.OpenNotes.HolderCount(a.Document!));
        Assert.True(a.Document!.IsDirty);
    }

    [Fact]
    public async Task ANewWindowStartedWithAMovedTab_ShowsIt_TakingOverItsNote()
    {
        var a = await OpenTabAsync(harness, "a.md");
        await OpenTabAsync(harness, "b.md");
        Workspace.SetPinned(a, true);
        Workspace.MoveToNewWindow(a, Placement);

        using var second = await StartAnotherWindowAsync(harness.Opener.Opened.Single());

        var shown = second.Workspace.ActiveTab!;
        Assert.Single(second.Workspace.AllTabs);
        Assert.Same(a.Document, shown.Document);
        Assert.True(shown.IsPinned);
        Assert.Equal(Placement, shown.StartPlacement);
        Assert.Equal(1, harness.OpenNotes.HolderCount(a.Document!));
        Assert.Same(second.Dialogs, a.Document!.Dialogs);
        Assert.Equal("a — Bugadillo", second.Window.Title);
    }

    [Fact]
    public async Task ANewTabPage_CanMove_ButNotProjectSettings_OrAWindowsOnlyTab()
    {
        var only = Workspace.ActiveTab!;
        Assert.False(Workspace.CanMoveToNewWindow(only));
        Workspace.MoveToNewWindow(only, placement: null);
        Assert.Empty(harness.Opener.Opened);

        var a = await OpenTabAsync(harness, "a.md");
        Workspace.NewTab();
        var page = Workspace.ActiveTab!;
        await Workspace.ShowProjectSettingsAsync(a);
        var settings = Workspace.ActiveTab!;

        Assert.False(Workspace.CanMoveToNewWindow(settings));
        Assert.True(Workspace.CanMoveToNewWindow(page));
        Workspace.MoveToNewWindow(page, placement: null);
        Workspace.MoveToNewWindow(page, placement: null);

        Assert.Equal(new MovedTab(TabKind.NewTab, null, IsPinned: false, null), harness.Opener.Opened.Single());
    }

    [Fact]
    public async Task Exit_AsksOnceAboutEveryWindowsUnsavedNotes()
    {
        var a = await OpenTabAsync(harness, "a.md");
        using var second = await StartAnotherWindowAsync();
        var b = await OpenTabAsync(second, "b.md");
        await second.Workspace.OpenAsync(a.Document!.NotePath!);
        Type(a.Document!, "a changed");
        Type(b.Document!, "b changed");

        harness.Answers.Then(null);
        Assert.False(await Workspace.ConfirmExitAsync());
        Assert.Equal(["a", "b"], harness.Answers.Shown.Single().ListItems);
        Assert.Empty(second.Answers.Shown);

        harness.Answers.Then("save");
        Assert.True(await Workspace.ConfirmExitAsync());
        Assert.Equal("b changed", await File.ReadAllTextAsync(b.Document!.NotePath!));
        Assert.Equal("a changed", await File.ReadAllTextAsync(a.Document!.NotePath!));
    }

    [Fact]
    public async Task ClosingAWindow_AsksOnlyAboutNotesNoOtherWindowShows()
    {
        var a = await OpenTabAsync(harness, "a.md");
        using var second = await StartAnotherWindowAsync();
        await second.Workspace.OpenAsync(a.Document!.NotePath!);
        Type(a.Document!, "a changed");

        Assert.True(await second.Window.ConfirmClose!());
        Assert.Empty(second.Answers.Shown);
    }

    [Fact]
    public async Task AClosedWindowsSharedNotes_UseAWindowStillShowingThem()
    {
        var a = await OpenTabAsync(harness, "a.md");
        var second = await StartAnotherWindowAsync();
        await second.Workspace.OpenAsync(a.Document!.NotePath!);
        var onlyInSecond = await OpenTabAsync(second, "b.md");
        Assert.Same(second.Dialogs, a.Document!.Dialogs);

        second.Window.Close();
        second.Dispose();

        Assert.Same(harness.Dialogs, a.Document.Dialogs);
        Assert.Equal(1, harness.OpenNotes.HolderCount(a.Document));
        Assert.Equal(0, harness.OpenNotes.HolderCount(onlyInSecond.Document!));
        Assert.Equal([Workspace], harness.OpenWindows.All);
    }

    [Fact]
    public void ActivatingTheWindow_RedrawsIt_ForChangesMadeInOtherWindows()
    {
        var changes = 0;
        Workspace.Changed += () => changes++;

        harness.Window.Activate();

        Assert.Equal(1, changes);
    }
}
