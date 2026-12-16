using AngleSharp.Dom;
using System.Globalization;
using Bugadillo.Core.Files;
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

    private IRenderedComponent<TabStrip> RenderStrip(TabGroup? group = null, bool isActiveGroup = true) =>
        Render<TabStrip>(parameters => parameters
            .Add(strip => strip.Group, group ?? Workspace.ActiveGroup)
            .Add(strip => strip.IsActiveGroup, isActiveGroup)
            .Add(strip => strip.OnCommand, request => requests.Add(request)));

    private static void ChooseFromMenu(IRenderedComponent<TabStrip> strip, Tab tab, string label)
    {
        TabElement(strip, tab).ContextMenu(new Microsoft.AspNetCore.Components.Web.MouseEventArgs { ClientX = 10, ClientY = 20 });
        strip.FindAll(".menu-item").Single(item => item.QuerySelector(".menu-label")!.TextContent == label).Click();
    }

    private static IElement MenuItem(IRenderedComponent<TabStrip> strip, string label) =>
        strip.FindAll(".menu-item").Single(item => item.QuerySelector(".menu-label")!.TextContent == label);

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
        Assert.DoesNotContain(b, Workspace.ActiveGroup.Tabs);
    }

    [Fact]
    public async Task RightClick_OpensTheTabsMenu_WhoseCommandsNameTheTab()
    {
        var a = await OpenNoteTabAsync("a.md", "# A");
        var strip = RenderStrip();

        ChooseFromMenu(strip, a, "Pin Tab");
        ChooseFromMenu(strip, a, "Split Right");

        Assert.Equal([new CommandRequest(Commands.PinTab, a.Id), new CommandRequest(Commands.SplitRight, a.Id)], requests);
        Assert.Empty(strip.FindAll(".menu-popup"));
    }

    [Fact]
    public async Task TheTabMenu_OffersDuplicateForNotes_AndSplitsForAllButProjectSettings()
    {
        var a = await OpenNoteTabAsync("a.md", "# A");
        Workspace.NewTab();
        var page = Workspace.ActiveTab!;
        Workspace.ShowProjectSettings(a);
        var settings = Workspace.ActiveTab!;
        var strip = RenderStrip();

        TabElement(strip, page).ContextMenu(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());
        Assert.Equal("true", MenuItem(strip, "Duplicate Tab").GetAttribute("aria-disabled"));
        Assert.Null(MenuItem(strip, "Split Down").GetAttribute("aria-disabled"));
        Assert.Null(MenuItem(strip, "Duplicate Tab").GetAttribute("title"));

        TabElement(strip, settings).ContextMenu(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());
        Assert.Equal("true", MenuItem(strip, "Split Down").GetAttribute("aria-disabled"));
        Assert.Equal("true", MenuItem(strip, "Move to New Window").GetAttribute("aria-disabled"));
    }

    [Fact]
    public async Task AnInactiveGroupsStrip_IsMarked_AndShowsItsOwnTabs()
    {
        var a = await OpenNoteTabAsync("a.md", "# A");
        Workspace.Split(a, SplitSide.Right);
        await OpenNoteTabAsync("b.md", "# B");

        var left = RenderStrip(Workspace.Groups[0], isActiveGroup: false);

        Assert.Contains("inactive-group", left.Find(".tab-strip").ClassList);
        Assert.Equal(Workspace.Groups[0].Id, left.Find(".tab-strip").GetAttribute("data-group-id"));
        Assert.Equal(["A"], left.FindAll(".tab-title").Select(title => title.TextContent));
        Assert.DoesNotContain("inactive-group", RenderStrip().Find(".tab-strip").ClassList);
    }

    [Fact]
    public async Task DoubleClickingTheEmptyStrip_OpensANewTabAtTheEnd()
    {
        var a = await OpenNoteTabAsync("a.md", "# A");
        await OpenNoteTabAsync("b.md", "# B");
        Workspace.Activate(a);
        var strip = RenderStrip();

        await strip.InvokeAsync(strip.Instance.NewTabAtEnd);

        Assert.Equal(["A", "B", "New Tab"], Workspace.ActiveGroup.Tabs.Select(tab => tab.Title));
        Assert.Equal(TabKind.NewTab, Workspace.ActiveTab!.Kind);
        strip.WaitForAssertion(() => Assert.Equal("New Tab", strip.Find(".tab.active").TextContent.Trim()));
    }

    [Fact]
    public async Task MiddleClickingATab_ClosesIt_UnlessItIsPinned()
    {
        var a = await OpenNoteTabAsync("a.md", "# A");
        var b = await OpenNoteTabAsync("b.md", "# B");
        Workspace.SetPinned(a, true);
        var strip = RenderStrip();

        await strip.InvokeAsync(() => strip.Instance.CloseTab(a.Id));
        await strip.InvokeAsync(() => strip.Instance.CloseTab("missing"));
        Assert.Equal([a, b], Workspace.ActiveGroup.Tabs);

        await strip.InvokeAsync(() => strip.Instance.CloseTab(b.Id));
        Assert.Equal([a], Workspace.ActiveGroup.Tabs);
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
        page.FindAll(".start-page-link").First(link => link.TextContent.Contains(text, StringComparison.Ordinal));

    [Fact]
    public async Task NewNote_TakesThePagesPlace_AndNewViewWaitsForViews()
    {
        await StartWorkspaceAsync();
        var page = RenderPage();

        Assert.True(Link(page, "New View").HasAttribute("disabled"));
        Assert.Empty(page.FindAll(".file-list-item"));
        Link(page, "New Note").Click();

        Assert.Equal(TabKind.Note, Assert.Single(Workspace.ActiveGroup.Tabs).Kind);
    }

    [Fact]
    public async Task OpenFileAndRecentFiles_OpenInThePagesPlace()
    {
        var recent = await OpenNoteTabAsync("recent.md", "# Recent");
        await Workspace.CloseAsync(recent);
        var page = RenderPage();

        Assert.Equal("recent.md", page.Find(".file-list-name").TextContent);
        Assert.Equal(Path.GetDirectoryName(recent.Document!.NotePath), page.Find(".file-list-folder > bdi").TextContent);
        Link(page, "recent.md").Click();
        page.WaitForAssertion(() => Assert.Equal("Recent", Assert.Single(Workspace.ActiveGroup.Tabs).Title));

        Workspace.NewTab();
        var other = UserFolder.File("other.md");
        await File.WriteAllTextAsync(other, "# Other");
        FileDialogs.OpenAnswers.Enqueue(other);
        var second = RenderPage();
        Link(second, "Open File").Click();
        second.WaitForAssertion(() => Assert.Equal(["Recent", "Other"], Workspace.ActiveGroup.Tabs.Select(tab => tab.Title)));
    }

    [Fact]
    public async Task RecentFiles_CanBeRemovedOneAtATime_OrCleared()
    {
        await StartWorkspaceAsync();
        var first = UserFolder.File("first.md");
        var second = UserFolder.File("second.md");
        Services.GetRequiredService<UserData>().State.SetList("recentFiles", [second, first]);
        var page = RenderPage();

        Assert.Equal("Remove second.md", page.FindAll(".file-list-remove")[0].GetAttribute("aria-label"));
        page.FindAll(".file-list-remove")[0].Click();
        page.WaitForAssertion(() => Assert.Equal(["first.md"], page.FindAll(".file-list-name").Select(name => name.TextContent)));
        Assert.Equal([first], Workspace.RecentFiles);

        Link(page, "Clear Recent Files").Click();
        page.WaitForAssertion(() => Assert.Empty(page.FindAll(".file-list-item")));
        Assert.Empty(Workspace.RecentFiles);
        Assert.DoesNotContain(page.FindAll(".start-page-link"), link => link.TextContent == "Clear Recent Files");
    }
}

public sealed class RecoveryPageTests : UiTestContext
{
    private RecoveryStore Store => new(Services.GetRequiredService<UserData>().RecoveryFolder);

    private async Task<IRenderedComponent<RecoveryPage>> RenderPageAsync()
    {
        await StartWorkspaceAsync();
        return Render<RecoveryPage>(parameters => parameters.Add(page => page.Tab, Workspace.ActiveTab!).Add(page => page.IsActive, true));
    }

    private static IElement Link(IRenderedComponent<RecoveryPage> page, string text) =>
        page.FindAll(".start-page-link").First(link => link.TextContent.Contains(text, StringComparison.Ordinal));

    [Fact]
    public async Task ItListsEachCopy_WithItsTitleAndTime_AndASavedNotesFolder()
    {
        var path = UserFolder.File("saved.md");
        await Store.WriteAsync(RecoveryKey.For(path), "no heading", Clock.Now);
        await Store.WriteAsync(RecoveryKey.For(null), "# Lost", Clock.Now.AddMinutes(-1));

        var page = await RenderPageAsync();

        Assert.Equal(TabKind.Recovery, Workspace.ActiveTab!.Kind);
        Assert.Equal(["saved", "Lost"], page.FindAll(".file-list-name").Select(name => name.TextContent));
        Assert.Equal(Clock.Now.LocalDateTime.ToString("g", CultureInfo.CurrentCulture), page.FindAll(".file-list-time")[0].TextContent);
        Assert.Equal(UserFolder.Path, page.Find(".file-list-folder > bdi").TextContent);
        Assert.Single(page.FindAll(".file-list-folder"));
        Assert.Equal(path, Link(page, "saved").GetAttribute("title"));
        Assert.Equal("Lost", Link(page, "Lost").GetAttribute("title"));
        Assert.Equal("Discard Lost", page.FindAll(".file-list-remove")[1].GetAttribute("aria-label"));
    }

    [Fact]
    public async Task ChoosingACopy_RestoresIt_AndItsCrossDiscardsIt()
    {
        await Store.WriteAsync(RecoveryKey.For(null), "# First", Clock.Now);
        await Store.WriteAsync(RecoveryKey.For(null), "# Second", Clock.Now.AddMinutes(-1));
        var page = await RenderPageAsync();
        var recovery = Workspace.ActiveTab!;

        Link(page, "First").Click();
        page.WaitForAssertion(() => Assert.Equal(["Second"], page.FindAll(".file-list-name").Select(name => name.TextContent)));
        Assert.Equal(["Recovery", "First"], Workspace.AllTabs.Select(tab => tab.Title));

        page.Find(".file-list-remove").Click();
        page.WaitForAssertion(() => Assert.DoesNotContain(recovery, Workspace.AllTabs));
        Assert.Equal(["First"], Workspace.AllTabs.Select(tab => tab.Title));
    }

    [Fact]
    public async Task RestoreAll_RestoresEveryCopy()
    {
        await Store.WriteAsync(RecoveryKey.For(null), "# First", Clock.Now);
        await Store.WriteAsync(RecoveryKey.For(null), "# Second", Clock.Now.AddMinutes(-1));
        var page = await RenderPageAsync();

        Link(page, "Restore All").Click();

        page.WaitForAssertion(() => Assert.Equal(["First", "Second"], Workspace.AllTabs.Select(tab => tab.Title)));
    }
}
