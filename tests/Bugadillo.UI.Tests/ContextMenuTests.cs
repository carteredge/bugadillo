using AngleSharp.Dom;
using Bugadillo.Core.Keyboard;
using Bugadillo.Core.Menus;

namespace Bugadillo.UI.Tests;

public sealed class ContextMenuTests : UiTestContext
{
    private static readonly MenuItem Menu = MenuItem.Submenu("Test",
        MenuItem.Action("Cu&t", Commands.Cut),
        MenuItem.Action("&Later"),
        MenuItem.Submenu("&Sort", MenuItem.Action("&A-Z", Commands.SortAscending), MenuItem.Action("&Z-A", Commands.SortDescending)),
        MenuItem.Action("&Word", Commands.ReplaceMisspelling, argument: "word"));

    private readonly List<CommandRequest> requests = [];

    private IEnumerable<string> RunCommands => requests.Select(request => request.Command);

    private IRenderedComponent<ContextMenu> RenderMenu() =>
        Render<ContextMenu>(parameters => parameters.Add(menu => menu.OnCommand, request => requests.Add(request)));

    private static async Task OpenAsync(IRenderedComponent<ContextMenu> menu, bool fromKeyboard = false) =>
        await menu.InvokeAsync(() => menu.Instance.Open(Menu, 12.5, 40, fromKeyboard, item => !item.IsPlaceholder));

    private static IElement Item(IRenderedComponent<ContextMenu> menu, string label) =>
        menu.FindAll(".menu-item").Single(item => item.QuerySelector(".menu-label")!.TextContent == label);

    private IEnumerable<object?> FocusedSelectors() =>
        JSInterop.Invocations.Where(invocation => invocation.Identifier == "focus").Select(invocation => invocation.Arguments[0]);

    [Fact]
    public async Task StartsClosed()
    {
        var menu = RenderMenu();

        await menu.InvokeAsync(menu.Instance.CloseFromOutside);

        Assert.False(menu.Instance.IsOpen);
        Assert.Empty(menu.FindAll(".menu-popup"));
        Assert.Contains(JSInterop.Invocations, invocation => invocation.Identifier == "registerContextMenu");
    }

    [Fact]
    public async Task Open_ShowsTheItemsAtThePoint_AndFocusesTheMenu()
    {
        var menu = RenderMenu();

        await OpenAsync(menu);

        Assert.True(menu.Instance.IsOpen);
        Assert.Equal("left: 12.5px; top: 40px", menu.Find(".context-menu").GetAttribute("style"));
        Assert.Equal(["Cut", "Later", "Sort", "Word"], menu.FindAll(".menu-label").Select(label => label.TextContent));
        Assert.Equal("true", Item(menu, "Later").GetAttribute("aria-disabled"));
        Assert.Empty(menu.FindAll(".access-key"));
        Assert.Equal(["[data-menu-list='0']"], FocusedSelectors());
        Assert.Contains(JSInterop.Invocations, invocation => invocation.Identifier == "keepMenusInView");
    }

    [Fact]
    public async Task OpenFromTheKeyboard_HighlightsTheFirstItemAndShowsAccessKeys()
    {
        var menu = RenderMenu();

        await OpenAsync(menu, fromKeyboard: true);

        Assert.Contains("highlighted", Item(menu, "Cut").ClassList);
        Assert.NotEmpty(menu.FindAll(".access-key"));
        Assert.Equal(["[data-menu-path='0-0']"], FocusedSelectors());
    }

    [Fact]
    public async Task ClickingAnItem_RunsItsCommandAndCloses()
    {
        var menu = RenderMenu();
        await OpenAsync(menu);

        Item(menu, "Cut").Click();

        Assert.Equal([Commands.Cut], RunCommands);
        Assert.False(menu.Instance.IsOpen);
        Assert.Contains(JSInterop.Invocations, invocation => invocation.Identifier == "restoreFocus");
    }

    [Fact]
    public async Task ClickingAnItem_PassesItsArgument()
    {
        var menu = RenderMenu();
        await OpenAsync(menu);

        Item(menu, "Word").Click();

        Assert.Equal([new CommandRequest(Commands.ReplaceMisspelling, "word")], requests);
    }

    [Fact]
    public async Task HoveringASubmenu_OpensIt()
    {
        var menu = RenderMenu();
        await OpenAsync(menu);

        Item(menu, "Sort").MouseMove();
        Item(menu, "Z-A").Click();

        Assert.Equal([Commands.SortDescending], RunCommands);
    }

    [Fact]
    public async Task Keys_NavigateAndEscapeCloses()
    {
        var menu = RenderMenu();
        await OpenAsync(menu, fromKeyboard: true);

        await menu.InvokeAsync(() => menu.Instance.HandleKey("ArrowDown"));
        Assert.Contains("highlighted", Item(menu, "Sort").ClassList);

        await menu.InvokeAsync(() => menu.Instance.HandleKey("Escape"));
        Assert.False(menu.Instance.IsOpen);
        Assert.Empty(requests);
    }

    [Fact]
    public async Task Keys_WhileClosed_AreIgnored()
    {
        var menu = RenderMenu();

        await menu.InvokeAsync(() => menu.Instance.HandleKey("Enter"));

        Assert.Empty(requests);
    }

    [Fact]
    public async Task ClickingOutside_Closes()
    {
        var menu = RenderMenu();
        await OpenAsync(menu);

        await menu.InvokeAsync(menu.Instance.CloseFromOutside);
        await menu.InvokeAsync(menu.Instance.CloseFromOutside);

        Assert.False(menu.Instance.IsOpen);
        Assert.Empty(menu.FindAll(".menu-popup"));
    }

    [Fact]
    public async Task Disposing_ReleasesTheBrowserSide()
    {
        RenderMenu();

        await DisposeComponentsAsync();

        Assert.Contains(JSInterop.Invocations, invocation => invocation.Identifier == "dispose");
    }
}
