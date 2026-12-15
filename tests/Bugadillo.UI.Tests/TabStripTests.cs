using AngleSharp.Dom;
using Bugadillo.Core.Keyboard;
using Bugadillo.Core.Settings;
using Bugadillo.Core.Tabs;
using Microsoft.Extensions.DependencyInjection;

namespace Bugadillo.UI.Tests;

public sealed class TabStripTests : UiTestContext
{
    private readonly BunitJSModuleInterop registration;
    private readonly List<CommandRequest> requests = [];

    public TabStripTests()
    {
        var module = JSInterop.SetupModule("./_content/Bugadillo.UI/tabs.js");
        module.Mode = JSRuntimeMode.Loose;
        registration = module.SetupModule(invocation => invocation.Identifier == "registerTabStrip");
        registration.Mode = JSRuntimeMode.Loose;
    }

    private IRenderedComponent<TabStrip> RenderStrip() =>
        Render<TabStrip>(parameters => parameters.Add(strip => strip.OnCommand, request => requests.Add(request)));

    private static IElement TabElement(IRenderedComponent<TabStrip> strip, Tab tab) => strip.Find($"#tab-{tab.Id}");

    [Fact]
    public async Task ShowsEachTab_MarkingTheActiveUnsavedAndPinnedOnes()
    {
        var a = await OpenNoteTabAsync("a.md", "# A");
        var b = await OpenNoteTabAsync("b.md", "# B");
        Type(b.Document!, "# B\n\nchanged");
        Workspace.SetPinned(a, true);

        var strip = RenderStrip();

        Assert.Equal(["A", "B"], strip.FindAll(".tab-title").Select(title => title.TextContent));
        Assert.Equal("tab active unsaved", TabElement(strip, b).ClassName);
        Assert.Equal("true", TabElement(strip, b).GetAttribute("aria-selected"));
        Assert.Equal($"panel-{a.Id}", TabElement(strip, a).GetAttribute("aria-controls"));
        Assert.Contains("pinned", TabElement(strip, a).ClassList);
        Assert.NotNull(TabElement(strip, a).QuerySelector(".tab-pin"));
        Assert.Equal(UserFolder.File("a.md"), TabElement(strip, a).GetAttribute("title"));
        Assert.Contains(registration.Invocations, invocation => invocation.Identifier == "scrollToActive");
    }

    [Fact]
    public async Task ATabOpenedLater_AppearsInTheStrip()
    {
        await StartWorkspaceAsync();
        var strip = RenderStrip();

        await strip.InvokeAsync(() => Workspace.NewTab());

        strip.WaitForAssertion(() => Assert.Equal(2, strip.FindAll(".tab").Count));
    }

    [Fact]
    public async Task ClickingATab_ActivatesIt_AndItsButtonsCloseOrUnpin()
    {
        var a = await OpenNoteTabAsync("a.md", "# A");
        var b = await OpenNoteTabAsync("b.md", "# B");
        var strip = RenderStrip();

        TabElement(strip, a).Click();
        Assert.Equal(a, Workspace.ActiveTab);

        Workspace.SetPinned(a, true);
        strip.Render();
        TabElement(strip, a).QuerySelector(".tab-pin")!.Click();
        Assert.False(a.IsPinned);

        TabElement(strip, b).QuerySelector(".tab-close")!.Click();
        Assert.DoesNotContain(b, Workspace.Group.Tabs);
    }

    [Fact]
    public async Task RightClick_OpensTheTabsMenu_WhoseCommandsNameTheTab()
    {
        var a = await OpenNoteTabAsync("a.md", "# A");
        var strip = RenderStrip();

        TabElement(strip, a).ContextMenu(new Microsoft.AspNetCore.Components.Web.MouseEventArgs { ClientX = 10, ClientY = 20 });
        strip.FindAll(".menu-item").Single(item => item.QuerySelector(".menu-label")!.TextContent == "Pin Tab").Click();

        Assert.Equal([new CommandRequest(Commands.PinTab, a.Id)], requests);
        Assert.Empty(strip.FindAll(".menu-popup"));
    }

    [Fact]
    public async Task DraggedTabs_MoveWhereTheyWereDropped()
    {
        var a = await OpenNoteTabAsync("a.md", "# A");
        var b = await OpenNoteTabAsync("b.md", "# B");
        var strip = RenderStrip();

        await strip.InvokeAsync(() => strip.Instance.MoveTab(b.Id, 0));
        await strip.InvokeAsync(() => strip.Instance.MoveTab("gone", 0));

        Assert.Equal([b, a], Workspace.Group.Tabs);
    }

    [Fact]
    public async Task DoubleClickingTheEmptyStrip_OpensANewTabAtTheEnd()
    {
        var a = await OpenNoteTabAsync("a.md", "# A");
        await OpenNoteTabAsync("b.md", "# B");
        Workspace.Activate(a);
        var strip = RenderStrip();

        await strip.InvokeAsync(strip.Instance.NewTabAtEnd);

        Assert.Equal(["A", "B", "New Tab"], Workspace.Group.Tabs.Select(tab => tab.Title));
        Assert.Equal(TabKind.NewTab, Workspace.ActiveTab!.Kind);
        strip.WaitForAssertion(() => Assert.Equal("New Tab", strip.Find(".tab.active").TextContent.Trim()));
    }

    [Fact]
    public async Task Disposing_ReleasesThePointerHandling()
    {
        await StartWorkspaceAsync();
        RenderStrip();

        await DisposeComponentsAsync();

        Assert.Contains(registration.Invocations, invocation => invocation.Identifier == "dispose");
    }
}

public sealed class NewTabPageTests : UiTestContext
{
    private IRenderedComponent<NewTabPage> RenderPage() =>
        Render<NewTabPage>(parameters => parameters.Add(page => page.Tab, Workspace.ActiveTab!).Add(page => page.IsActive, true));

    private static IElement Link(IRenderedComponent<NewTabPage> page, string text) =>
        page.FindAll(".new-tab-link").First(link => link.TextContent.Contains(text, StringComparison.Ordinal));

    [Fact]
    public async Task NewNote_TakesThePagesPlace_AndNewViewWaitsForViews()
    {
        await StartWorkspaceAsync();
        var page = RenderPage();

        Assert.True(Link(page, "New View").HasAttribute("disabled"));
        Assert.Empty(page.FindAll(".new-tab-recent"));
        Link(page, "New Note").Click();

        Assert.Equal(TabKind.Note, Assert.Single(Workspace.Group.Tabs).Kind);
    }

    [Fact]
    public async Task OpenFileAndRecentFiles_OpenInThePagesPlace()
    {
        var recent = await OpenNoteTabAsync("recent.md", "# Recent");
        await Workspace.CloseAsync(recent);
        var page = RenderPage();

        Assert.Equal("recent.md", page.Find(".new-tab-name").TextContent);
        Assert.Equal(Path.GetDirectoryName(recent.Document!.NotePath), page.Find(".new-tab-folder > bdi").TextContent);
        Link(page, "recent.md").Click();
        page.WaitForAssertion(() => Assert.Equal("Recent", Assert.Single(Workspace.Group.Tabs).Title));

        Workspace.NewTab();
        var other = UserFolder.File("other.md");
        await File.WriteAllTextAsync(other, "# Other");
        FileDialogs.OpenAnswers.Enqueue(other);
        var second = RenderPage();
        Link(second, "Open File").Click();
        second.WaitForAssertion(() => Assert.Equal(["Recent", "Other"], Workspace.Group.Tabs.Select(tab => tab.Title)));
    }

    [Fact]
    public async Task RecentFiles_CanBeRemovedOneAtATime_OrCleared()
    {
        await StartWorkspaceAsync();
        var first = UserFolder.File("first.md");
        var second = UserFolder.File("second.md");
        Services.GetRequiredService<UserData>().State.SetList("recentFiles", [second, first]);
        var page = RenderPage();

        Assert.Equal("Remove second.md", page.FindAll(".new-tab-remove")[0].GetAttribute("aria-label"));
        page.FindAll(".new-tab-remove")[0].Click();
        page.WaitForAssertion(() => Assert.Equal(["first.md"], page.FindAll(".new-tab-name").Select(name => name.TextContent)));
        Assert.Equal([first], Workspace.RecentFiles);

        Link(page, "Clear Recent Files").Click();
        page.WaitForAssertion(() => Assert.Empty(page.FindAll(".new-tab-recent")));
        Assert.Empty(Workspace.RecentFiles);
        Assert.DoesNotContain(page.FindAll(".new-tab-link"), link => link.TextContent == "Clear Recent Files");
    }
}
