using AngleSharp.Dom;
using Bugadillo.Core.Keyboard;
using Bugadillo.Core.Menus;

namespace Bugadillo.UI.Tests;

public sealed class AppMenuBarTests : UiTestContext
{
    private static readonly EditorState Editing = new(IsPreview: false, CanUndo: true, CanRedo: false, CanComment: true, CanUncomment: false, WordWrap: true);

    private readonly List<string> commands = [];

    private IRenderedComponent<AppMenuBar> RenderMenuBar(EditorState? state = null) =>
        Render<AppMenuBar>(parameters => parameters
            .Add(menuBar => menuBar.OnCommand, (CommandRequest request) => commands.Add(request.Command))
            .Add(menuBar => menuBar.GetEditorState, () => Task.FromResult(state ?? Editing)));

    private static IElement Item(IRenderedComponent<AppMenuBar> menuBar, string label) =>
        menuBar.FindAll(".menu-item").Single(item => item.QuerySelector(".menu-label")!.TextContent == label);

    private static void OpenMenu(IRenderedComponent<AppMenuBar> menuBar, string label) =>
        menuBar.FindAll(".menu-bar-item").Single(button => button.TextContent == label).Click();

    [Fact]
    public void NewMenus_TakeEffectOnceTheMenusAreClosed_AndCarryArguments()
    {
        var requests = new List<CommandRequest>();
        var menuBar = Render<AppMenuBar>(parameters => parameters
            .Add(bar => bar.OnCommand, (CommandRequest request) => requests.Add(request))
            .Add(bar => bar.GetEditorState, () => Task.FromResult(Editing)));
        OpenMenu(menuBar, "File");

        menuBar.Render(parameters => parameters.Add(bar => bar.Menus, MenuBar.Create([@"C:\a.md"], [])));
        Item(menuBar, "Open Recent File").Click();
        Assert.Equal("true", Item(menuBar, "No recent files").GetAttribute("aria-disabled"));
        Assert.Null(Item(menuBar, "No recent files").GetAttribute("title"));
        Item(menuBar, "No recent files").Click();
        Assert.Empty(requests);

        OpenMenu(menuBar, "File");
        menuBar.Render(parameters => parameters.Add(bar => bar.Menus, MenuBar.Create([@"C:\a.md"], [])));
        OpenMenu(menuBar, "File");
        Item(menuBar, "Open Recent File").Click();
        Item(menuBar, @"1 C:\a.md").Click();

        Assert.Equal(new CommandRequest(Commands.OpenRecentFile, @"C:\a.md"), Assert.Single(requests));
    }

    [Fact]
    public void DisabledItems_SayWhy()
    {
        var menuBar = Render<AppMenuBar>(parameters => parameters
            .Add(bar => bar.GetEditorState, () => Task.FromResult(Editing))
            .Add(bar => bar.GetFileStatus, () => FileStatus.Default with { IsReadOnly = true }));

        OpenMenu(menuBar, "File");

        Assert.Equal(FileStatus.ReadOnlyReason, Item(menuBar, "Save").GetAttribute("title"));
        Assert.Null(Item(menuBar, "Save As...").GetAttribute("title"));
    }

    [Fact]
    public void RendersTheMenusOnAMenuBar()
    {
        var menuBar = RenderMenuBar();

        Assert.Equal("menubar", menuBar.Find(".menu-bar").GetAttribute("role"));
        Assert.Equal(["File", "Edit", "Insert", "View"], menuBar.FindAll(".menu-bar-item").Select(button => button.TextContent));
        Assert.Empty(menuBar.FindAll(".menu-popup"));
    }

    [Fact]
    public void ClickingAMenu_OpensIt_AndClickingAgainClosesIt()
    {
        var menuBar = RenderMenuBar();

        OpenMenu(menuBar, "File");
        Assert.Equal("true", menuBar.Find(".menu-bar-item").GetAttribute("aria-expanded"));
        Assert.Contains("New Note", menuBar.Find(".menu-popup").TextContent);

        OpenMenu(menuBar, "File");
        Assert.Empty(menuBar.FindAll(".menu-popup"));
    }

    [Fact]
    public void Placeholders_AreDisabledAndSaySo()
    {
        var menuBar = RenderMenuBar();
        OpenMenu(menuBar, "File");

        var newNote = Item(menuBar, "New from Template...");
        Assert.Equal("true", newNote.GetAttribute("aria-disabled"));
        Assert.Equal(MenuList.NotAvailableYet, newNote.GetAttribute("title"));
        Assert.Null(Item(menuBar, "Exit").GetAttribute("aria-disabled"));
    }

    [Fact]
    public void Items_ReflectTheEditor()
    {
        var menuBar = RenderMenuBar();
        OpenMenu(menuBar, "Edit");

        Assert.Null(Item(menuBar, "Undo").GetAttribute("aria-disabled"));
        Assert.Equal("true", Item(menuBar, "Redo").GetAttribute("aria-disabled"));
        Assert.Equal("true", Item(menuBar, "Uncomment").GetAttribute("aria-disabled"));
        Assert.Null(Item(menuBar, "Uncomment").GetAttribute("title"));
    }

    [Fact]
    public void Items_ShowTheirShortcuts()
    {
        var menuBar = RenderMenuBar();
        OpenMenu(menuBar, "Edit");

        Assert.Equal("Ctrl+Z", Item(menuBar, "Undo").QuerySelector(".menu-shortcut")!.TextContent);
    }

    [Fact]
    public void Toggles_ShowTheirState()
    {
        Layout.ToggleStatusBar();
        var menuBar = RenderMenuBar();
        OpenMenu(menuBar, "View");

        Assert.Equal("menuitemcheckbox", Item(menuBar, "Word Wrap").GetAttribute("role"));
        Assert.Equal("true", Item(menuBar, "Word Wrap").GetAttribute("aria-checked"));
        Assert.Equal("false", Item(menuBar, "Status Bar").GetAttribute("aria-checked"));
        Assert.NotNull(Item(menuBar, "Word Wrap").QuerySelector(".icon"));
    }

    [Fact]
    public void ClickingAnItem_RunsItsCommandAndCloses()
    {
        var menuBar = RenderMenuBar();
        OpenMenu(menuBar, "File");

        Item(menuBar, "Exit").Click();

        Assert.Equal([Commands.Exit], commands);
        Assert.Empty(menuBar.FindAll(".menu-popup"));
    }

    [Fact]
    public void ClickingADisabledItem_DoesNothing()
    {
        var menuBar = RenderMenuBar();
        OpenMenu(menuBar, "File");

        Item(menuBar, "New from Template...").Click();

        Assert.Empty(commands);
        Assert.NotEmpty(menuBar.FindAll(".menu-popup"));
    }

    [Fact]
    public void HoveringASubmenu_OpensIt()
    {
        var menuBar = RenderMenuBar();
        OpenMenu(menuBar, "Edit");

        Item(menuBar, "Sort").MouseMove();

        Assert.Equal("true", Item(menuBar, "Sort").GetAttribute("aria-expanded"));
        Item(menuBar, "Z-A").Click();
        Assert.Equal([Commands.SortDescending], commands);
    }

    [Fact]
    public async Task MovingOverTheHighlightedItem_KeepsItsSubmenuAsItIs()
    {
        var menuBar = RenderMenuBar();
        OpenMenu(menuBar, "Edit");
        Item(menuBar, "Sort").MouseMove();
        await menuBar.InvokeAsync(() => menuBar.Instance.HandleKey("ArrowDown"));
        Assert.Contains("highlighted", Item(menuBar, "A-Z").ClassList);

        Item(menuBar, "Sort").MouseMove();

        Assert.Contains("highlighted", Item(menuBar, "A-Z").ClassList);
    }

    [Fact]
    public void HoveringAnotherMenu_WhileOneIsOpen_SwitchesToIt()
    {
        var menuBar = RenderMenuBar();
        OpenMenu(menuBar, "File");

        menuBar.FindAll(".menu-bar-item")[1].MouseEnter();

        Assert.Contains("Undo", menuBar.Find(".menu-popup").TextContent);
    }

    [Fact]
    public async Task Alt_ShowsAccessKeys_AndKeysNavigateAndRun()
    {
        var menuBar = RenderMenuBar();

        await menuBar.InvokeAsync(() => menuBar.Instance.ToggleKeyboardAccess());
        Assert.Contains("show-access-keys", menuBar.Find(".menu-bar").ClassList);
        Assert.Equal("F", menuBar.Find(".menu-bar-item .access-key").TextContent);

        await menuBar.InvokeAsync(() => menuBar.Instance.HandleKey("ArrowRight"));
        await menuBar.InvokeAsync(() => menuBar.Instance.HandleKey("ArrowDown"));
        Assert.Contains("highlighted", Item(menuBar, "Undo").ClassList);

        await menuBar.InvokeAsync(() => menuBar.Instance.HandleKey("Enter"));
        Assert.Equal([Commands.Undo], commands);
        Assert.DoesNotContain("show-access-keys", menuBar.Find(".menu-bar").ClassList);
    }

    [Fact]
    public async Task AltAgain_LeavesTheMenuBar()
    {
        var menuBar = RenderMenuBar();
        await menuBar.InvokeAsync(() => menuBar.Instance.ToggleKeyboardAccess());

        await menuBar.InvokeAsync(() => menuBar.Instance.ToggleKeyboardAccess());

        Assert.DoesNotContain("show-access-keys", menuBar.Find(".menu-bar").ClassList);
    }

    [Fact]
    public async Task Escape_ClosesTheMenuBar()
    {
        var menuBar = RenderMenuBar();
        await menuBar.InvokeAsync(() => menuBar.Instance.ToggleKeyboardAccess());

        await menuBar.InvokeAsync(() => menuBar.Instance.HandleKey("Escape"));

        Assert.DoesNotContain("show-access-keys", menuBar.Find(".menu-bar").ClassList);
    }

    [Fact]
    public async Task AltWithALetter_OpensThatMenu()
    {
        var menuBar = RenderMenuBar();

        await menuBar.InvokeAsync(() => menuBar.Instance.OpenByAccessKey("V"));

        Assert.Contains("Zoom In", menuBar.Find(".menu-popup").TextContent);
        Assert.Contains("highlighted", Item(menuBar, "Zoom In").ClassList);
    }

    [Fact]
    public async Task AltWithAnUnknownLetter_DoesNothing()
    {
        var menuBar = RenderMenuBar();

        await menuBar.InvokeAsync(() => menuBar.Instance.OpenByAccessKey("Q"));
        await menuBar.InvokeAsync(() => menuBar.Instance.OpenByAccessKey(""));

        Assert.Empty(menuBar.FindAll(".menu-popup"));
    }

    [Fact]
    public async Task ClickingOutside_ClosesAnOpenMenu()
    {
        var menuBar = RenderMenuBar();
        OpenMenu(menuBar, "File");

        await menuBar.InvokeAsync(menuBar.Instance.CloseFromOutside);
        await menuBar.InvokeAsync(menuBar.Instance.CloseFromOutside);

        Assert.Empty(menuBar.FindAll(".menu-popup"));
    }

    [Fact]
    public async Task KeyboardFocus_FollowsTheHighlight()
    {
        var menuBar = RenderMenuBar();

        await menuBar.InvokeAsync(() => menuBar.Instance.ToggleKeyboardAccess());
        await menuBar.InvokeAsync(() => menuBar.Instance.HandleKey("ArrowRight"));
        await menuBar.InvokeAsync(() => menuBar.Instance.HandleKey("ArrowDown"));
        await menuBar.InvokeAsync(() => menuBar.Instance.HandleKey("ArrowUp"));

        var focused = JSInterop.Invocations.Where(invocation => invocation.Identifier == "focus").Select(invocation => invocation.Arguments[0]).ToList();
        Assert.Equal(["[data-menu-path='0']", "[data-menu-path='1']", "[data-menu-path='1-0']", "[data-menu-path='1-17']"], focused);
    }

    [Fact]
    public async Task KeyboardFocus_GoesToAMenuWithNothingToHighlight()
    {
        var menuBar = RenderMenuBar(EditorState.Unavailable with { IsPreview = true });
        await menuBar.InvokeAsync(() => menuBar.Instance.OpenByAccessKey("I"));

        Assert.Contains(JSInterop.Invocations, invocation => invocation.Identifier == "focus" && (string)invocation.Arguments[0]! == "[data-menu-list='2']");
    }

    [Fact]
    public void OpenMenus_AreKeptInView()
    {
        var menuBar = RenderMenuBar();

        OpenMenu(menuBar, "File");

        Assert.Contains(JSInterop.Invocations, invocation => invocation.Identifier == "keepMenusInView");
    }

    [Fact]
    public void ChangingTheLayout_UpdatesTheMenu()
    {
        var menuBar = RenderMenuBar();
        OpenMenu(menuBar, "View");

        Layout.ToggleStatusBar();

        menuBar.WaitForAssertion(() => Assert.Equal("false", Item(menuBar, "Status Bar").GetAttribute("aria-checked")));
    }

    [Fact]
    public async Task Disposing_ReleasesTheBrowserSide()
    {
        var menuBar = RenderMenuBar();

        await DisposeComponentsAsync();

        Assert.Contains(JSInterop.Invocations, invocation => invocation.Identifier == "dispose");
        Assert.Null(Record.Exception(Layout.ToggleStatusBar));
    }
}
