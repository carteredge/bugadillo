using Bugadillo.Core.Keyboard;
using Bugadillo.Core.Menus;

namespace Bugadillo.Core.Tests.Menus;

public sealed class MenuDefinitionsTests
{
    private static IEnumerable<MenuItem> AllMenus(IReadOnlyList<MenuItem> items) =>
        items.Where(item => item.Kind == MenuItemKind.Submenu).SelectMany(item => AllMenus(item.Items).Prepend(item));

    private static IReadOnlyList<MenuItem> EditorContextMenus { get; } = [ContextMenus.Editor(isInList: false), ContextMenus.Editor(isInList: true)];

    private static string SortItems(MenuItem contextMenu) =>
        string.Join(", ", AllMenus(contextMenu.Items.Where(item => item.Label == "Sort").ToList())
            .SelectMany(menu => menu.Items)
            .Select(item => item.Command ?? item.Label));

    [Fact]
    public void EditorContextMenu_OutsideAList_SortsEveryLevel() =>
        Assert.Equal("sortAscending, sortDescending", SortItems(ContextMenus.Editor(isInList: false)));

    [Fact]
    public void EditorContextMenu_InAList_OffersShallowDeepAndCustomSorts() =>
        Assert.Equal(
            "Shallow Sort, Deep Sort, sortListCustom, sortListShallowAscending, sortListShallowDescending, sortListDeepAscending, sortListDeepDescending",
            SortItems(ContextMenus.Editor(isInList: true)));

    [Fact]
    public void EditorContextMenu_HasTheEditItems() =>
        Assert.Equal(
            ["Undo", "Redo", "", "Cut", "Copy", "Paste", "", "Clear Formatting", "Comment", "Uncomment", "", "Select All", "Sort"],
            ContextMenus.Editor(isInList: false).Items.Select(item => item.Label));

    [Fact]
    public void EditorContextMenus_HaveUniqueAccessKeysAndKnownCommands()
    {
        var known = typeof(Commands).GetFields().Select(field => (string)field.GetValue(null)!).ToHashSet();
        foreach (var menu in EditorContextMenus.SelectMany(contextMenu => AllMenus([contextMenu])))
        {
            var items = menu.Items.Where(item => item.Kind != MenuItemKind.Separator).ToList();
            Assert.All(items, item => Assert.NotNull(item.AccessKey));
            Assert.Equal(items.Count, items.Select(item => item.AccessKey).Distinct().Count());
            Assert.All(items.Select(item => item.Command).OfType<string>(), command => Assert.Contains(command, known));
        }
    }

    [Fact]
    public void MenuBar_HasTheSpecsMenusInOrder() =>
        Assert.Equal(["File", "Edit", "Insert", "View"], MenuBar.Menus.Select(menu => menu.Label));

    [Fact]
    public void EveryItemHasAnAccessKey() =>
        Assert.All(AllMenus(MenuBar.Menus).SelectMany(menu => menu.Items).Concat(MenuBar.Menus).Where(item => item.Kind != MenuItemKind.Separator),
            item => Assert.NotNull(item.AccessKey));

    [Fact]
    public void AccessKeys_AreUniqueWithinEachMenu()
    {
        Assert.Equal(MenuBar.Menus.Count, MenuBar.Menus.Select(menu => menu.AccessKey).Distinct().Count());
        foreach (var menu in AllMenus(MenuBar.Menus))
        {
            var keys = menu.Items.Where(item => item.Kind != MenuItemKind.Separator).Select(item => item.AccessKey).ToList();
            Assert.True(keys.Count == keys.Distinct().Count(), $"The {menu.Label} menu reuses an access key.");
        }
    }

    [Fact]
    public void Commands_UsedByMenusAndButtonsExist()
    {
        var known = typeof(Commands).GetFields().Select(field => (string)field.GetValue(null)!).ToHashSet();
        var used = AllMenus(MenuBar.Menus).SelectMany(menu => menu.Items).Select(item => item.Command)
            .Concat(Toolbar.Buttons.Select(button => button.Command))
            .OfType<string>();

        Assert.All(used, command => Assert.Contains(command, known));
    }

    [Fact]
    public void EditMenu_ShowsShortcutsFromTheRegistry()
    {
        var edit = MenuBar.Menus.Single(menu => menu.Label == "Edit");

        Assert.Equal("Ctrl+Y", edit.Items.Single(item => item.Label == "Redo").ShortcutLabel);
        Assert.Equal("Shift+F3", edit.Items.Single(item => item.Label == "Find Previous").ShortcutLabel);
        Assert.Null(edit.Items.Single(item => item.Label == "Comment").ShortcutLabel);
    }

    [Fact]
    public void MenuItem_LabelAndAccessKey_ComeFromTheMarkedText()
    {
        var item = MenuItem.Action("Find Ne&xt");

        Assert.Equal("Find Next", item.Label);
        Assert.Equal('X', item.AccessKey);
        Assert.Equal(7, item.AccessKeyIndex);
    }

    [Fact]
    public void MenuItem_WithoutMarker_HasNoAccessKey()
    {
        Assert.Null(MenuItem.Action("Plain").AccessKey);
        Assert.Null(MenuItem.Action("Ends with &").AccessKey);
        Assert.Equal(-1, MenuItem.Action("Plain").AccessKeyIndex);
    }

    [Fact]
    public void Placeholders_AreItemsWithoutCommandsAndMenusOfOnlyPlaceholders()
    {
        Assert.True(MenuItem.Action("Later").IsPlaceholder);
        Assert.False(MenuItem.Action("Now", Commands.Undo).IsPlaceholder);
        Assert.False(MenuItem.Separator.IsPlaceholder);
        Assert.True(MenuItem.Submenu("Empty").IsPlaceholder);
        Assert.True(MenuItem.Submenu("Later", MenuItem.Action("A"), MenuItem.Separator).IsPlaceholder);
        Assert.False(MenuItem.Submenu("Mixed", MenuItem.Action("A"), MenuItem.Action("B", Commands.Undo)).IsPlaceholder);
    }

    [Fact]
    public void Toolbar_HasTheSpecsButtons()
    {
        Assert.Equal(["View", "Toggle Preview", "Insert Table", "Insert Footnote", "Bookmark"], Toolbar.Buttons.Select(button => button.Tooltip));
        Assert.Equal([true, false, false, false, true], Toolbar.Buttons.Select(button => button.IsPlaceholder));
    }

    [Fact]
    public void ToolbarMenuButton_WithoutItems_IsAPlaceholder() =>
        Assert.True(new ToolbarButton("x", "x", ToolbarButtonKind.Menu).IsPlaceholder);
}
