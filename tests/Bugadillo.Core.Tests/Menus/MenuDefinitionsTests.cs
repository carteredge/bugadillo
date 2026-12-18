using Bugadillo.Core.Keyboard;
using Bugadillo.Core.Markdown;
using Bugadillo.Core.Menus;
using Bugadillo.Core.Spelling;

namespace Bugadillo.Core.Tests.Menus;

public sealed class MenuDefinitionsTests
{
    private static IEnumerable<MenuItem> AllMenus(IReadOnlyList<MenuItem> items) =>
        items.Where(item => item.Kind == MenuItemKind.Submenu).SelectMany(item => AllMenus(item.Items).Prepend(item));

    private static IReadOnlyList<MenuItem> EditorContextMenus { get; } =
    [
        ContextMenus.Editor(isInList: false), ContextMenus.Editor(isInList: true),
        ContextMenus.ExplorerItem(), ContextMenus.ExplorerItem(opensScreen: true), ContextMenus.ExplorerSpace, ContextMenus.Explorer,
    ];

    [Fact]
    public void AFileWithAScreen_CanBeEditedAsPlainText_FromTheTopOfItsMenu()
    {
        Assert.Equal(Commands.ExplorerEditAsPlainText, ContextMenus.ExplorerItem(opensScreen: true).Items[0].Command);
        Assert.DoesNotContain(ContextMenus.ExplorerItem().Items, item => item.Command == Commands.ExplorerEditAsPlainText);
    }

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
    public void EditorContextMenu_OnAMisspelling_StartsWithSuggestionsAndSpellingActions()
    {
        var misspelling = new Misspelling(new TextRange(0, 3), "teh", ["the", "R&D"]);

        var menu = ContextMenus.Editor(isInList: false, misspelling, canAddToProject: true).Items;

        Assert.Equal(["the", "R&D", "", "Add to Dictionary", "Add to Project Dictionary", "Ignore All", "", "Undo"], menu.Take(8).Select(item => item.Label));
        Assert.Equal((Commands.ReplaceMisspelling, "R&D"), (menu[1].Command, menu[1].Argument));
        Assert.Null(menu[0].AccessKey);
        Assert.Equal(
            [Commands.AddToDictionary, Commands.AddToProjectDictionary, Commands.IgnoreAllMisspellings],
            menu.Skip(3).Take(3).Select(item => item.Command));
        var spellingKeys = menu.Skip(3).Take(3).Select(item => item.AccessKey);
        var editKeys = menu.Skip(7).Where(item => item.Kind != MenuItemKind.Separator).Select(item => item.AccessKey);
        Assert.Empty(spellingKeys.Intersect(editKeys));
    }

    [Fact]
    public void EditorContextMenu_ForAWordWithoutSuggestions_OrAnUntitledNote()
    {
        var menu = ContextMenus.Editor(isInList: true, new Misspelling(new TextRange(0, 5), "qzxjw", []), canAddToProject: false).Items;

        Assert.True(menu[0].IsPlaceholder);
        Assert.Equal("No Suggestions", menu[0].Label);
        Assert.DoesNotContain(menu, item => item.Command == Commands.AddToProjectDictionary);
    }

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
        Assert.All(AllMenus(MenuBar.Menus).SelectMany(menu => menu.Items).Concat(MenuBar.Menus).Where(item => item.Kind is not (MenuItemKind.Separator or MenuItemKind.Message)),
            item => Assert.NotNull(item.AccessKey));

    [Fact]
    public void AccessKeys_AreUniqueWithinEachMenu_ExceptTheApprovedSharedOnes()
    {
        // The File menu ran out of letters in task 10; the engineer approved these items sharing a key.
        string[] approvedShared = ["Save", "Project Settings", "Open Recent Project", "Export Project"];

        Assert.Equal(MenuBar.Menus.Count, MenuBar.Menus.Select(menu => menu.AccessKey).Distinct().Count());
        foreach (var menu in AllMenus(MenuBar.Menus))
        {
            var keys = menu.Items
                .Where(item => item.Kind != MenuItemKind.Separator && !approvedShared.Contains(item.Label))
                .Select(item => item.AccessKey)
                .ToList();
            Assert.True(keys.Count == keys.Distinct().Count(), $"The {menu.Label} menu reuses an access key.");
        }
    }

    [Fact]
    public void FileMenu_SharedAccessKeys_AreTheApprovedPairs()
    {
        var file = MenuBar.Menus[0].Items;
        char? KeyOf(string label) => file.Single(item => item.Label == label).AccessKey;

        Assert.Equal('S', KeyOf("Save"));
        Assert.Equal('S', KeyOf("Project Settings"));
        Assert.Equal('J', KeyOf("Open Recent Project"));
        Assert.Equal('J', KeyOf("Export Project"));
    }

    [Fact]
    public void RecentFiles_AreNumberedWithAccessKeysUpToNine_AndCarryTheirPath()
    {
        var paths = Enumerable.Range(1, 10).Select(number => $@"C:\R&D\note{number}.md").ToList();

        var recent = MenuBar.Create(paths, [])[0].Items.Single(item => item.Label == "Open Recent File").Items;

        Assert.Equal(@"1 C:\R&D\note1.md", recent[0].Label);
        Assert.Equal('1', recent[0].AccessKey);
        Assert.Equal(paths[0], recent[0].Argument);
        Assert.Equal(Commands.OpenRecentFile, recent[0].Command);
        Assert.Null(recent[9].AccessKey);
        Assert.Equal(@"10 C:\R&D\note10.md", recent[9].Label);
        Assert.Equal(MenuItemKind.Separator, recent[10].Kind);
        Assert.Equal(("Clear Recent Files", Commands.ClearRecentFiles), (recent[11].Label, recent[11].Command));
        Assert.Equal(12, recent.Count);
    }

    [Fact]
    public void RecentProjects_ListLikeRecentFiles_WithTheirOwnCommands()
    {
        var recent = MenuBar.Create([], [@"C:\Notes", @"D:\Work"])[0].Items.Single(item => item.Label == "Open Recent Project").Items;

        Assert.Equal([@"1 C:\Notes", @"2 D:\Work", "", "Clear Recent Projects"], recent.Select(item => item.Label));
        Assert.Equal((Commands.OpenRecentProject, @"D:\Work"), (recent[1].Command, recent[1].Argument));
        Assert.Equal(Commands.ClearRecentProjects, recent[3].Command);
        var empty = Assert.Single(MenuBar.Create([], [])[0].Items.Single(item => item.Label == "Open Recent Project").Items);
        Assert.Equal((MenuItemKind.Message, "No recent projects"), (empty.Kind, empty.Label));
    }

    [Fact]
    public void TheExplorersMenu_ShowsAllFiles()
    {
        var item = Assert.Single(ContextMenus.Explorer.Items);

        Assert.Equal((MenuItemKind.Toggle, Commands.ToggleShowAllFiles, 'A'), (item.Kind, item.Command, item.AccessKey));
    }

    [Fact]
    public void NoRecentFiles_SaysSo_RatherThanBeingAPlaceholder()
    {
        var recent = MenuBar.Create([], [])[0].Items.Single(item => item.Label == "Open Recent File");

        var message = Assert.Single(recent.Items);
        Assert.Equal((MenuItemKind.Message, "No recent files"), (message.Kind, message.Label));
        Assert.False(message.IsPlaceholder);
        Assert.False(recent.IsPlaceholder);
    }

    [Theory]
    [InlineData("&Save", "Save", 0)]
    [InlineData("R&&D &Notes", "R&D Notes", 4)]
    [InlineData("A&&B", "A&B", -1)]
    [InlineData("Trailing&", "Trailing", 8)]
    [InlineData("&One &Two", "One Two", 0)]
    public void Labels_ReadAccessKeys_AndDoubledAmpersands(string text, string label, int accessKeyIndex)
    {
        var item = MenuItem.Action(text);

        Assert.Equal(label, item.Label);
        Assert.Equal(accessKeyIndex, item.AccessKeyIndex);
        Assert.Equal(accessKeyIndex >= 0 && accessKeyIndex < label.Length ? char.ToUpperInvariant(label[accessKeyIndex]) : null, item.AccessKey);
    }

    [Fact]
    public void Literal_KeepsAmpersandsAsWritten() =>
        Assert.Equal("R&D", MenuItem.Action(MenuItem.Literal("R&D")).Label);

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
