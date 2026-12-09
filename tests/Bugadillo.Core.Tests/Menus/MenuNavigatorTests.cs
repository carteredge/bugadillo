using Bugadillo.Core.Menus;

namespace Bugadillo.Core.Tests.Menus;

public sealed class MenuNavigatorTests
{
    // File: Open, Recent >, (separator), Disabled, Exit
    // Edit: Cut, Copy, Clear, Close (two items share C)
    // Empty: only placeholders
    private static readonly IReadOnlyList<MenuItem> Menus =
    [
        MenuItem.Submenu("&File",
            MenuItem.Action("&Open", "open"),
            MenuItem.Submenu("&Recent", MenuItem.Action("&One", "one"), MenuItem.Action("&Two", "two")),
            MenuItem.Separator,
            MenuItem.Action("&Disabled"),
            MenuItem.Action("E&xit", "exit")),
        MenuItem.Submenu("&Edit",
            MenuItem.Action("Cu&t", "cut"),
            MenuItem.Action("&Copy", "copy"),
            MenuItem.Action("&Clear", "clear"),
            MenuItem.Action("&Close", "close")),
        MenuItem.Submenu("Em&pty", MenuItem.Action("&Later")),
    ];

    private static MenuNavigator Navigator() => new(Menus, IsEnabled);

    private static bool IsEnabled(MenuItem item) => item.Kind == MenuItemKind.Submenu
        ? item.Items.Any(IsEnabled)
        : item.Kind != MenuItemKind.Separator && !item.IsPlaceholder;

    private static MenuNavigator Press(params string[] keys)
    {
        var navigator = Navigator();
        navigator.Activate(showAccessKeys: true);
        foreach (var key in keys)
        {
            navigator.HandleKey(key);
        }

        return navigator;
    }

    // The File menu as a context menu, opened from the keyboard.
    private static (MenuNavigator Navigator, MenuResult Last) PressInContextMenu(params string[] keys)
    {
        var navigator = new MenuNavigator([Menus[0]], IsEnabled, isContextMenu: true);
        navigator.Activate(showAccessKeys: true);
        navigator.OpenMenu(0, highlightFirst: true);
        var last = MenuResult.Handled;
        foreach (var key in keys)
        {
            last = navigator.HandleKey(key);
        }

        return (navigator, last);
    }

    [Fact]
    public void ContextMenu_EscapeInItsMenu_ClosesIt()
    {
        var (navigator, last) = PressInContextMenu("Escape");

        Assert.Equal(MenuResult.Closed, last);
        Assert.False(navigator.IsActive);
    }

    [Fact]
    public void ContextMenu_EscapeInASubmenu_GoesBackToTheMenu() =>
        Assert.Equal([0, 1], PressInContextMenu("ArrowDown", "ArrowRight", "Escape").Navigator.Path);

    [Theory]
    [InlineData("ArrowLeft")]
    [InlineData("ArrowRight")]
    public void ContextMenu_LeftAndRight_StayInTheMenu(string key) =>
        Assert.Equal([0, 0], PressInContextMenu(key).Navigator.Path);

    [Fact]
    public void ContextMenu_LeftInASubmenu_ClosesTheSubmenu() =>
        Assert.Equal([0, 1], PressInContextMenu("ArrowDown", "ArrowRight", "ArrowLeft").Navigator.Path);

    [Fact]
    public void Activate_FocusesTheFirstMenuWithoutOpeningIt()
    {
        var navigator = Press();

        Assert.True(navigator.IsActive);
        Assert.False(navigator.IsMenuOpen);
        Assert.Equal(0, navigator.FocusedMenu);
        Assert.True(navigator.ShowAccessKeys);
    }

    [Fact]
    public void Inactive_LeavesKeysAlone()
    {
        var navigator = Navigator();

        Assert.Equal(MenuResult.Unhandled, navigator.HandleKey("ArrowDown"));
        Assert.Null(navigator.FocusedMenu);
    }

    [Fact]
    public void ArrowsOnTheBar_MoveBetweenMenusAndWrap()
    {
        Assert.Equal([1], Press("ArrowRight").Path);
        Assert.Equal([2], Press("ArrowLeft").Path);
        Assert.Equal([0], Press("ArrowRight", "ArrowRight", "ArrowRight").Path);
    }

    [Theory]
    [InlineData("ArrowDown")]
    [InlineData("Enter")]
    [InlineData(" ")]
    public void OpeningFromTheBar_HighlightsTheFirstItem(string key) =>
        Assert.Equal([0, 0], Press(key).Path);

    [Fact]
    public void ArrowUpFromTheBar_HighlightsTheLastItem() =>
        Assert.Equal([0, 4], Press("ArrowUp").Path);

    [Fact]
    public void ArrowsInAMenu_SkipSeparatorsAndDisabledItemsAndWrap()
    {
        Assert.Equal([0, 1], Press("ArrowDown", "ArrowDown").Path);
        Assert.Equal([0, 4], Press("ArrowDown", "ArrowDown", "ArrowDown").Path);
        Assert.Equal([0, 0], Press("ArrowDown", "ArrowDown", "ArrowDown", "ArrowDown").Path);
        Assert.Equal([0, 4], Press("ArrowDown", "ArrowUp").Path);
    }

    [Fact]
    public void HomeAndEnd_JumpToTheEnds()
    {
        Assert.Equal([0, 4], Press("ArrowDown", "End").Path);
        Assert.Equal([0, 0], Press("ArrowDown", "End", "Home").Path);
    }

    [Fact]
    public void HomeOnTheBar_IsNotHandled() =>
        Assert.Equal(MenuResult.Unhandled, Press().HandleKey("Home"));

    [Fact]
    public void ArrowRightOnASubmenu_OpensIt_AndArrowLeftClosesIt()
    {
        var navigator = Press("ArrowDown", "ArrowDown", "ArrowRight");
        Assert.Equal([0, 1, 0], navigator.Path);
        Assert.Equal("One", navigator.ItemsAt(2)[navigator.HighlightedAt(2)].Label);

        navigator.HandleKey("ArrowLeft");
        Assert.Equal([0, 1], navigator.Path);
    }

    [Fact]
    public void ArrowsSidewaysInAMenu_SwitchToTheNextOpenMenu()
    {
        Assert.Equal([1, 0], Press("ArrowDown", "ArrowRight").Path);
        Assert.Equal([2, -1], Press("ArrowDown", "ArrowLeft").Path);
    }

    [Fact]
    public void Enter_RunsTheHighlightedCommandAndCloses()
    {
        var navigator = Press("ArrowDown");

        var result = navigator.HandleKey("Enter");

        Assert.Equal(MenuResultKind.Run, result.Kind);
        Assert.Equal("open", result.Item!.Command);
        Assert.False(navigator.IsActive);
        Assert.False(navigator.ShowAccessKeys);
    }

    [Fact]
    public void Enter_OnASubmenu_OpensIt() =>
        Assert.Equal([0, 1, 0], Press("ArrowDown", "ArrowDown", "Enter").Path);

    [Fact]
    public void Enter_WithNothingHighlighted_DoesNothing()
    {
        var navigator = Press("ArrowRight", "ArrowRight", "ArrowDown");

        Assert.Equal([2, -1], navigator.Path);
        Assert.Equal(MenuResult.Handled, navigator.HandleKey("Enter"));
        Assert.True(navigator.IsActive);
    }

    [Fact]
    public void Escape_ClosesOneLevelAtATime()
    {
        var navigator = Press("ArrowDown", "ArrowDown", "ArrowRight");

        Assert.Equal(MenuResult.Handled, navigator.HandleKey("Escape"));
        Assert.Equal([0, 1], navigator.Path);
        Assert.Equal(MenuResult.Handled, navigator.HandleKey("Escape"));
        Assert.Equal([0], navigator.Path);
        Assert.Equal(MenuResult.Closed, navigator.HandleKey("Escape"));
        Assert.False(navigator.IsActive);
    }

    [Fact]
    public void Tab_ClosesTheMenus()
    {
        var navigator = Press("ArrowDown");

        Assert.Equal(MenuResult.Closed, navigator.HandleKey("Tab"));
        Assert.False(navigator.IsActive);
    }

    [Fact]
    public void OtherKeys_AreNotHandled() =>
        Assert.Equal(MenuResult.Unhandled, Press("ArrowDown").HandleKey("F5"));

    [Fact]
    public void AccessKeyOnTheBar_OpensThatMenu() =>
        Assert.Equal([1, 0], Press("e").Path);

    [Fact]
    public void UnknownAccessKeyOnTheBar_IsSwallowed()
    {
        var navigator = Press();

        Assert.Equal(MenuResult.Handled, navigator.HandleKey("q"));
        Assert.Equal([0], navigator.Path);
    }

    [Fact]
    public void AccessKeyInAMenu_RunsItsOnlyItem()
    {
        var navigator = Press("ArrowDown");

        var result = navigator.HandleKey("x");

        Assert.Equal("exit", result.Item!.Command);
    }

    [Fact]
    public void AccessKeyInAMenu_OpensASubmenu() =>
        Assert.Equal([0, 1, 0], Press("ArrowDown", "r").Path);

    [Fact]
    public void AccessKeyInAMenu_SharedByItems_MovesBetweenThem()
    {
        Assert.Equal([1, 1], Press("e", "c").Path);
        Assert.Equal([1, 2], Press("e", "c", "c").Path);
        Assert.Equal([1, 3], Press("e", "c", "c", "c").Path);
        Assert.Equal([1, 1], Press("e", "c", "c", "c", "c").Path);
    }

    [Fact]
    public void AccessKeyInAMenu_ForADisabledItem_DoesNothing()
    {
        var navigator = Press("ArrowDown");

        Assert.Equal(MenuResult.Handled, navigator.HandleKey("d"));
        Assert.Equal([0, 0], navigator.Path);
    }

    [Fact]
    public void OpenByAccessKey_OpensTheMenuAndShowsAccessKeys()
    {
        var navigator = Navigator();

        Assert.True(navigator.OpenByAccessKey('f'));
        Assert.Equal([0, 0], navigator.Path);
        Assert.True(navigator.ShowAccessKeys);
        Assert.False(Navigator().OpenByAccessKey('q'));
    }

    [Fact]
    public void ToggleMenu_OpensWithoutAHighlight_AndClosesWhenOpen()
    {
        var navigator = Navigator();

        Assert.Equal(MenuResult.Handled, navigator.ToggleMenu(1));
        Assert.Equal([1, -1], navigator.Path);
        Assert.Equal(MenuResult.Closed, navigator.ToggleMenu(1));
        Assert.False(navigator.IsActive);
    }

    [Fact]
    public void HoverMenu_SwitchesOnlyWhileAMenuIsOpen()
    {
        var navigator = Navigator();
        navigator.HoverMenu(1);
        Assert.False(navigator.IsActive);

        navigator.ToggleMenu(0);
        navigator.HoverMenu(1);
        Assert.Equal([1, -1], navigator.Path);
    }

    [Fact]
    public void HoverItem_HighlightsAndOpensSubmenus()
    {
        var navigator = Navigator();
        navigator.ToggleMenu(0);

        navigator.HoverItem(1, 1);
        Assert.Equal([0, 1, -1], navigator.Path);

        navigator.HoverItem(1, 0);
        Assert.Equal([0, 0], navigator.Path);
    }

    [Fact]
    public void Choose_RunsACommand_AndIgnoresDisabledItems()
    {
        var navigator = Navigator();
        navigator.ToggleMenu(0);

        Assert.Equal(MenuResult.Handled, navigator.Choose(1, 3));
        Assert.True(navigator.IsActive);

        var result = navigator.Choose(1, 0);
        Assert.Equal("open", result.Item!.Command);
        Assert.False(navigator.IsActive);
    }
}
