using Bugadillo.Core.Tabs;
using Bugadillo.Tests.Fakes;
using static Bugadillo.Tests.Fakes.WorkspaceHarness;

namespace Bugadillo.Core.Tests.Tabs;

public sealed class WorkspaceGroupTests : IAsyncLifetime
{
    private WorkspaceHarness harness = null!;

    private Workspace Workspace => harness.Workspace;

    private DialogAnswers Answers => harness.Answers;

    private static IEnumerable<string> TitlesIn(TabGroup group) => group.Tabs.Select(tab => tab.Title);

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

    private async Task<Tab> OpenTabAsync(string name)
    {
        var path = await harness.WriteNoteAsync(name, $"# {Path.GetFileNameWithoutExtension(name)}");
        await harness.OpenAsync(path);
        return Workspace.ActiveTab!;
    }

    [Fact]
    public async Task Splitting_OpensTheNoteAgainInANewGroup_SharingTheNote()
    {
        var a = await OpenTabAsync("a.md");

        Workspace.Split(a, SplitSide.Right);

        Assert.Equal(2, Workspace.Groups.Count);
        var right = Workspace.Groups[1];
        Assert.Same(right, Workspace.ActiveGroup);
        Assert.NotSame(a, right.Active);
        Assert.Same(a.Document, right.Active!.Document);
        Assert.Equal(2, harness.OpenNotes.HolderCount(a.Document!));
        Assert.Equal(TitlesIn(Workspace.Groups[0]), TitlesIn(right));
    }

    [Fact]
    public async Task SplittingANewTabPage_OpensAnotherOne_AndProjectSettingsCantBeSplit()
    {
        Workspace.Split(Workspace.ActiveTab!, SplitSide.Down);
        Assert.Equal([Tab.NewTabTitle], TitlesIn(Workspace.ActiveGroup));
        Assert.Equal(2, Workspace.Groups.Count);

        var a = await OpenTabAsync("a.md");
        await Workspace.ShowProjectSettingsAsync(a);
        var settings = Workspace.ActiveTab!;
        Assert.False(Workspace.CanSplit(settings));
        Assert.True(Workspace.CanSplit(a));
        Workspace.Split(settings, SplitSide.Right);
        Assert.Equal(2, Workspace.Groups.Count);
    }

    [Fact]
    public async Task Opening_GoesToTheActiveGroup_EvenWhenAnotherGroupShowsTheNote()
    {
        var a = await OpenTabAsync("a.md");
        Workspace.Split(a, SplitSide.Right);
        var left = Workspace.Groups[0];
        var right = Workspace.Groups[1];
        var b = await OpenTabAsync("b.md");
        Assert.Equal(["a", "b"], TitlesIn(right));

        Workspace.Activate(a);
        await harness.OpenAsync(b.Document!.NotePath!);

        Assert.Equal(["a", "b"], TitlesIn(left));
        Assert.Same(left, Workspace.ActiveGroup);
        Assert.Same(b.Document, Workspace.ActiveNote);

        await harness.OpenAsync(a.Document!.NotePath!);
        Assert.Equal(["a", "b"], TitlesIn(left));
        Assert.Same(a, Workspace.ActiveTab);
    }

    [Fact]
    public async Task NewTabsAndTabSwitching_StayInTheActiveGroup()
    {
        var a = await OpenTabAsync("a.md");
        var b = await OpenTabAsync("b.md");
        Workspace.Split(b, SplitSide.Right);
        var right = Workspace.ActiveGroup;
        await OpenTabAsync("c.md");

        Workspace.ActivateNeighbor(next: true);
        Assert.Same(right, Workspace.ActiveGroup);
        Workspace.CycleRecent(forward: true);
        Workspace.EndCycle();
        Assert.Same(right, Workspace.ActiveGroup);

        Workspace.NewTab();
        Assert.Equal(["b", "c", Tab.NewTabTitle], TitlesIn(right));
        Workspace.NewTab(a);
        Assert.Equal(["a", Tab.NewTabTitle, "b"], TitlesIn(Workspace.Groups[0]));
        Assert.Same(Workspace.Groups[0], Workspace.ActiveGroup);

        Workspace.NewTabAtEnd(right);
        Assert.Equal(Tab.NewTabTitle, TitlesIn(right).Last());
        Assert.Same(right, Workspace.ActiveGroup);
    }

    [Fact]
    public async Task ClosingAGroupsLastTab_ClosesTheGroup_AndTheLastUsedGroupBecomesActive()
    {
        var a = await OpenTabAsync("a.md");
        Workspace.Split(a, SplitSide.Right);
        var middle = Workspace.ActiveTab!;
        Workspace.Split(middle, SplitSide.Right);
        var right = Workspace.ActiveTab!;
        Workspace.Activate(a);
        Workspace.Activate(middle);

        await Workspace.CloseAsync(middle);

        Assert.Equal(2, Workspace.Groups.Count);
        Assert.Same(a, Workspace.ActiveTab);

        await Workspace.CloseAsync(a);
        Assert.Same(right, Workspace.ActiveTab);
        Assert.Same(Workspace.Layout.Root, Workspace.ActiveGroup);

        await Workspace.CloseAsync(right);
        Assert.Equal([Tab.NewTabTitle], TitlesIn(Workspace.ActiveGroup));
        Assert.Single(Workspace.Groups);
    }

    [Fact]
    public async Task ClosingATabInAnotherGroup_KeepsTheActiveGroup()
    {
        var a = await OpenTabAsync("a.md");
        Workspace.Split(a, SplitSide.Right);
        var copy = Workspace.ActiveTab!;
        var b = await OpenTabAsync("b.md");
        Workspace.Activate(a);

        await Workspace.CloseAsync(b);

        Assert.Same(a, Workspace.ActiveTab);
        Assert.Same(copy, Workspace.Groups[1].Active);
    }

    [Fact]
    public async Task TabMenuCloseCommands_CloseOnlyInTheTabsGroup()
    {
        var a = await OpenTabAsync("a.md");
        await OpenTabAsync("b.md");
        Workspace.Split(a, SplitSide.Down);
        var below = Workspace.ActiveGroup;
        var c = await OpenTabAsync("c.md");
        var d = await OpenTabAsync("d.md");

        await Workspace.CloseOthersAsync(c);
        Assert.Equal(["c"], TitlesIn(below));
        Assert.Equal(["a", "b"], TitlesIn(Workspace.Groups[0]));

        await Workspace.CloseToTheRightAsync(a);
        await Workspace.CloseToTheLeftAsync(a);
        Assert.Equal(["a"], TitlesIn(Workspace.Groups[0]));

        await Workspace.CloseUnpinnedAsync(c);
        Assert.Single(Workspace.Groups);
        await Workspace.CloseAllAsync(a);
        Assert.Equal([Tab.NewTabTitle], TitlesIn(Workspace.ActiveGroup));
        Assert.DoesNotContain(d, Workspace.AllTabs);
    }

    [Fact]
    public async Task MovingATabToAnotherGroup_KeepsItsNote_AndClosesAGroupLeftEmpty()
    {
        var a = await OpenTabAsync("a.md");
        Workspace.Split(a, SplitSide.Right);
        var right = Workspace.ActiveGroup;
        var left = Workspace.Groups[0];
        var b = await OpenTabAsync("b.md");
        var holders = harness.OpenNotes.HolderCount(b.Document!);

        Workspace.MoveToGroup(b, left, 0);
        Assert.Equal(["b", "a"], TitlesIn(left));
        Assert.Same(b, Workspace.ActiveTab);
        Assert.Equal(holders, harness.OpenNotes.HolderCount(b.Document!));

        Workspace.MoveToGroup(b, left, -1);
        Assert.Equal(["a", "b"], TitlesIn(left));

        Workspace.MoveToGroup(right.Active!, left, 1);
        Assert.Single(Workspace.Groups);
        Assert.Equal(["a", "a", "b"], TitlesIn(Workspace.ActiveGroup));
        Assert.Same(Workspace.Layout.Root, Workspace.ActiveGroup);
    }

    [Fact]
    public async Task APinnedTabMovedToAnotherGroup_StaysAmongThePinnedTabs()
    {
        var a = await OpenTabAsync("a.md");
        Workspace.Split(a, SplitSide.Right);
        var right = Workspace.ActiveGroup;
        await OpenTabAsync("b.md");
        Workspace.SetPinned(a, true);

        Workspace.MoveToGroup(a, right, -1);

        Assert.Equal(["a", "a", "b"], TitlesIn(right));
        Assert.True(right.Tabs[0].IsPinned);
    }

    [Fact]
    public async Task DroppingATabOnAGroupsEdge_MovesItIntoANewGroupThere()
    {
        var a = await OpenTabAsync("a.md");
        var b = await OpenTabAsync("b.md");

        Workspace.MoveToNewGroup(b, Workspace.ActiveGroup, SplitSide.Down);
        Assert.Equal(2, Workspace.Groups.Count);
        Assert.Equal(["b"], TitlesIn(Workspace.Groups[1]));
        Assert.Same(b, Workspace.ActiveTab);

        // A group's only tab can't split its own group; moving it beside another group closes its old one.
        Workspace.MoveToNewGroup(b, Workspace.Groups[1], SplitSide.Right);
        Assert.Equal(2, Workspace.Groups.Count);
        Workspace.MoveToNewGroup(b, Workspace.Groups[0], SplitSide.Left);
        Assert.Equal(2, Workspace.Groups.Count);
        Assert.Equal([["b"], ["a"]], Workspace.Groups.Select(group => TitlesIn(group).ToList()));
        Assert.Equal(SplitOrientation.Row, ((LayoutSplit)Workspace.Layout.Root).Orientation);
        Assert.Same(a, Workspace.Groups[1].Active);
    }

    [Fact]
    public async Task GroupsCanBeFocusedByNumber_OrByDirection()
    {
        var a = await OpenTabAsync("a.md");
        Workspace.Split(a, SplitSide.Right);
        var right = Workspace.ActiveTab!;
        Workspace.Split(right, SplitSide.Down);
        var below = Workspace.ActiveTab!;

        Workspace.FocusGroup(0);
        Assert.Same(a, Workspace.ActiveTab);
        Workspace.FocusGroup(7);
        Workspace.FocusGroup(-1);
        Assert.Same(a, Workspace.ActiveTab);

        Workspace.FocusNeighbor(SplitSide.Right);
        Assert.Same(below, Workspace.ActiveTab);
        Workspace.FocusNeighbor(SplitSide.Up);
        Assert.Same(right, Workspace.ActiveTab);
        Workspace.FocusNeighbor(SplitSide.Up);
        Assert.Same(right, Workspace.ActiveTab);
        Workspace.FocusNeighbor(SplitSide.Left);
        Assert.Same(a, Workspace.ActiveTab);
    }

    [Fact]
    public async Task DividersMoveAndEvenOut_AndTellTheUi()
    {
        var a = await OpenTabAsync("a.md");
        Workspace.Split(a, SplitSide.Right);
        var split = (LayoutSplit)Workspace.Layout.Root;
        var changes = 0;
        Workspace.Changed += () => changes++;

        Workspace.MoveDivider(split, 0, 0.3, 0.1);
        Assert.Equal(0.3, split.ChildSizes[0], 6);
        Workspace.EvenOut(split, 0);
        Assert.Equal(0.5, split.ChildSizes[0], 6);
        Assert.Equal(2, changes);
    }

    [Fact]
    public async Task ProjectSettings_IsOneTabInTheWindow_AndStaysWhenItsNotesClose()
    {
        var a = await OpenTabAsync("a.md");
        Workspace.Split(a, SplitSide.Right);
        var copy = Workspace.ActiveTab!;
        await Workspace.ShowProjectSettingsAsync(copy);
        var settings = Workspace.ActiveTab!;

        await Workspace.ShowProjectSettingsAsync(a);
        Assert.Same(settings, Workspace.ActiveTab);
        Assert.Same(Workspace.Groups[1], Workspace.ActiveGroup);

        await Workspace.CloseAsync(a);
        Assert.Contains(settings, Workspace.AllTabs);
        Workspace.MoveToNewGroup(settings, Workspace.Groups[0], SplitSide.Down);
        Assert.Equal(2, Workspace.Groups.Count);

        await Workspace.CloseAsync(copy);
        Assert.Contains(settings, Workspace.AllTabs);
        await Workspace.CloseAsync(settings);
        Assert.Single(Workspace.Groups);
        Assert.Equal([Tab.NewTabTitle], TitlesIn(Workspace.ActiveGroup));
    }

    [Fact]
    public async Task WindowWideCommands_CoverEveryGroup()
    {
        var a = await OpenTabAsync("a.md");
        Workspace.Split(a, SplitSide.Right);
        var b = await OpenTabAsync("b.md");
        Type(a.Document!, "a changed");
        Type(b.Document!, "b changed");
        Answers.Then("cancel");

        Assert.False(await Workspace.ConfirmCloseAsync());
        Assert.Equal(["a", "b"], Answers.Shown.Single().Items!);

        Assert.True(await Workspace.SaveAllAsync());
        Assert.Equal("b changed", await File.ReadAllTextAsync(b.Document!.NotePath!));
        Assert.Equal("a changed", await File.ReadAllTextAsync(a.Document!.NotePath!));
    }

    [Fact]
    public async Task LinksOpenInTheGroupOfTheTabTheyWereFollowedFrom()
    {
        var a = await OpenTabAsync("a.md");
        Workspace.Split(a, SplitSide.Right);
        var path = await harness.WriteNoteAsync("c.md", "# c");

        await Workspace.OpenAsync(path, beside: a);

        Assert.Equal(["a", "c"], TitlesIn(Workspace.Groups[0]));
        Assert.Same(Workspace.Groups[0], Workspace.ActiveGroup);
    }
}
