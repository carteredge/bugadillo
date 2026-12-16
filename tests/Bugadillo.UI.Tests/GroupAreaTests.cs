using Bugadillo.Core.Tabs;

namespace Bugadillo.UI.Tests;

public sealed class GroupAreaTests : UiTestContext
{
    private readonly BunitJSModuleInterop tabs;

    public GroupAreaTests()
    {
        tabs = JSInterop.SetupModule("./_content/Bugadillo.UI/tabs.js");
        tabs.Mode = JSRuntimeMode.Loose;
    }

    private IRenderedComponent<GroupArea> RenderArea() => Render<GroupArea>();

    [Fact]
    public async Task EachGroup_GetsAStripAndItsActiveTabsPane_PlacedFromTheLayout()
    {
        var a = await OpenNoteTabAsync("a.md", "# A");
        Workspace.Split(a, SplitSide.Right);
        var copy = Workspace.ActiveTab!;
        await OpenNoteTabAsync("b.md", "# B");

        var area = RenderArea();

        var strips = area.FindAll(".group-strip");
        Assert.Equal(["left: 0%; top: 0%; width: 50%;", "left: 50%; top: 0%; width: 50%;"], strips.Select(strip => strip.GetAttribute("style")));
        Assert.Equal(["A", "A B"], strips.Select(strip => string.Join(' ', strip.QuerySelectorAll(".tab-title").Select(title => title.TextContent))));
        var frames = area.FindAll(".group-frame");
        Assert.Equal(["1", "2"], frames.Select(frame => frame.GetAttribute("data-tab-count")));
        Assert.Equal(
            "left: 50%; top: calc(0% + var(--tab-strip-height)); width: 50%; height: calc(100% - var(--tab-strip-height));",
            area.Find($"#panel-{copy.Id}").GetAttribute("style"));
        Assert.Equal(2, area.FindAll(".document-pane:not(.hidden)").Count);
        Assert.Contains("hidden", area.Find($"#panel-{copy.Id}").ClassList);

        var divider = area.Find(".group-divider");
        Assert.Equal("Row", divider.GetAttribute("data-orientation"));
        Assert.Contains("row", divider.ClassList);
        Assert.Equal("left: 50%; top: 0%; width: 0%; height: 100%;", divider.GetAttribute("style"));
    }

    [Fact]
    public async Task DoubleClickingADivider_EvensOutTheGroupsBesideIt_AndDraggingItMovesIt()
    {
        var a = await OpenNoteTabAsync("a.md", "# A");
        Workspace.Split(a, SplitSide.Down);
        var split = (LayoutSplit)Workspace.Layout.Root;
        var area = RenderArea();

        await area.InvokeAsync(() => area.Instance.MoveDivider(split.Id, 0, 0.25, 0.1));
        Assert.Equal(0.25, split.ChildSizes[0], 6);
        area.WaitForAssertion(() => Assert.Contains("column", area.Find(".group-divider").ClassList));
        Assert.Equal("left: 0%; top: 25%; width: 100%; height: 0%;", area.Find(".group-divider").GetAttribute("style"));

        area.Find(".group-divider").DoubleClick();
        Assert.Equal(0.5, split.ChildSizes[0], 6);

        await area.InvokeAsync(() => area.Instance.MoveDivider("gone", 0, 0.25, 0.1));
        Assert.Equal(0.5, split.ChildSizes[0], 6);
    }

    [Fact]
    public async Task DroppedTabs_MoveIntoStripsAndGroups_OrSplitAGroup()
    {
        var a = await OpenNoteTabAsync("a.md", "# A");
        var b = await OpenNoteTabAsync("b.md", "# B");
        var area = RenderArea();
        var group = Workspace.ActiveGroup;

        await area.InvokeAsync(() => area.Instance.MoveTab(b.Id, group.Id, 0));
        Assert.Equal([b, a], group.Tabs);

        await area.InvokeAsync(() => area.Instance.SplitTab(b.Id, group.Id, "Right"));
        Assert.Equal(2, Workspace.Groups.Count);
        Assert.Same(b, Workspace.Groups[1].Active);

        await area.InvokeAsync(() => area.Instance.MoveTab(a.Id, Workspace.Groups[1].Id, -1));
        Assert.Equal([b, a], Workspace.ActiveGroup.Tabs);
        Assert.Single(Workspace.Groups);

        await area.InvokeAsync(() => area.Instance.MoveTab("gone", group.Id, 0));
        await area.InvokeAsync(() => area.Instance.MoveTab(a.Id, "gone", 0));
        await area.InvokeAsync(() => area.Instance.SplitTab(a.Id, Workspace.ActiveGroup.Id, "Sideways"));
        Assert.Single(Workspace.Groups);
        area.WaitForAssertion(() => Assert.Single(area.FindAll(".group-strip")));
    }

    [Fact]
    public async Task APane_KeepsItsPlaceInThePage_WhenItsTabMovesToAnotherGroup()
    {
        var a = await OpenNoteTabAsync("a.md", "# A");
        var b = await OpenNoteTabAsync("b.md", "# B");
        var area = RenderArea();
        var before = area.FindAll(".document-pane").Select(pane => pane.Id).ToList();

        await area.InvokeAsync(() => Workspace.MoveToNewGroup(a, Workspace.ActiveGroup, SplitSide.Right));

        area.WaitForAssertion(() => Assert.Equal(2, area.FindAll(".group-strip").Count));
        Assert.Equal(before, area.FindAll(".document-pane").Select(pane => pane.Id));
        Assert.Equal($"panel-{b.Id}", before[1]);
    }

    [Fact]
    public async Task ClickingOrFocusingAPaneInAnotherGroup_MakesThatGroupActive()
    {
        var a = await OpenNoteTabAsync("a.md", "# A");
        Workspace.Split(a, SplitSide.Right);
        var copy = Workspace.ActiveTab!;
        var area = RenderArea();

        area.Find($"#panel-{a.Id}").MouseDown();
        Assert.Same(a, Workspace.ActiveTab);
        area.Find($"#panel-{a.Id}").MouseDown();
        await area.InvokeAsync(() => area.Instance.ActivatePane(copy.Id));
        Assert.Same(copy, Workspace.ActiveTab);
        await area.InvokeAsync(() => area.Instance.ActivatePane(copy.Id));
        await area.InvokeAsync(() => area.Instance.ActivatePane("closed"));
        Assert.Same(copy, Workspace.ActiveTab);
        Assert.Equal(copy.Id, area.Find($"#panel-{copy.Id}").GetAttribute("data-tab-id"));
    }

    [Fact]
    public async Task TheDragHandling_IsSetUpWithTheEnvironmentsValues_AndReleased()
    {
        await StartWorkspaceAsync();
        RenderArea();

        var registration = Assert.Single(tabs.Invocations, invocation => invocation.Identifier == "registerGroupArea");
        Assert.Equal(5, registration.Arguments.Count);
        await DisposeComponentsAsync();
    }
}
