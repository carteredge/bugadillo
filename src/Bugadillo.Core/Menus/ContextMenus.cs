using Bugadillo.Core.Keyboard;
using Bugadillo.Core.Spelling;

namespace Bugadillo.Core.Menus;

// Right-click menus. Each is a submenu whose items are the menu's contents, so MenuNavigator can treat it as a
// menu bar with one menu.
public static class ContextMenus
{
    // The editor's menu. Sort offers A-Z and Z-A, which sort every level; inside a list it offers shallow, deep,
    // and custom sorts of that list instead. On a misspelled word, its suggestions and the spelling actions come
    // first. Suggestions have no access keys, as in Windows; a word that has none shows a disabled placeholder.
    public static MenuItem Editor(bool isInList, Misspelling? misspelling = null, bool canAddToProject = false) =>
        MenuItem.Submenu("Editor", [.. SpellingItems(misspelling, canAddToProject), .. EditorItems(isInList)]);

    private static IEnumerable<MenuItem> SpellingItems(Misspelling? misspelling, bool canAddToProject)
    {
        if (misspelling is null)
        {
            return [];
        }

        IEnumerable<MenuItem> suggestions = misspelling.Suggestions.Count == 0
            ? [MenuItem.Action("No Suggestions")]
            : misspelling.Suggestions.Select(suggestion => MenuItem.Action(MenuItem.Literal(suggestion), Commands.ReplaceMisspelling, argument: suggestion));
        IEnumerable<MenuItem> projectItem = canAddToProject ? [MenuItem.Action("Add to Pro&ject Dictionary", Commands.AddToProjectDictionary)] : [];
        return
        [
            .. suggestions,
            MenuItem.Separator,
            MenuItem.Action("Add to &Dictionary", Commands.AddToDictionary),
            .. projectItem,
            MenuItem.Action("&Ignore All", Commands.IgnoreAllMisspellings),
            MenuItem.Separator,
        ];
    }

    private static MenuItem[] EditorItems(bool isInList) =>
    [
        MenuItem.Action("&Undo", Commands.Undo),
        MenuItem.Action("&Redo", Commands.Redo),
        MenuItem.Separator,
        MenuItem.Action("Cu&t", Commands.Cut),
        MenuItem.Action("&Copy", Commands.Copy),
        MenuItem.Action("&Paste", Commands.Paste),
        MenuItem.Separator,
        MenuItem.Action("Clear &Formatting", Commands.ClearFormatting),
        MenuItem.Action("Co&mment", Commands.Comment),
        MenuItem.Action("U&ncomment", Commands.Uncomment),
        MenuItem.Separator,
        MenuItem.Action("Select &All", Commands.SelectAll),
        isInList ? ListSort : Sort,
    ];

    // A tab's menu, from concept.md, with Close Unpinned (design.md). Each item carries the tab's ID. Select All Tabs
    // waits for tab grouping. Which items apply to a tab is decided by IsTabItemEnabled.
    // The project explorer's "..." menu.
    public static MenuItem Explorer { get; } = MenuItem.Submenu("Explorer",
        MenuItem.Toggle("Show &All Files", Commands.ToggleShowAllFiles));

    // A file or folder in the explorer's tree (the engineer's list). A system file that opens a screen of its own (the
    // project file opens Project Settings) can also be edited as plain text.
    public static MenuItem ExplorerItem(bool opensScreen = false) => MenuItem.Submenu("Explorer Item",
        opensScreen ? [MenuItem.Action("Edit &As Plain Text", Commands.ExplorerEditAsPlainText), MenuItem.Separator, .. ExplorerItemCommands] : ExplorerItemCommands);

    private static readonly MenuItem[] ExplorerItemCommands =
    [
        MenuItem.Action("New &File...", Commands.ExplorerNewFile),
        MenuItem.Action("New F&older...", Commands.ExplorerNewFolder),
        MenuItem.Separator,
        MenuItem.Action("Cu&t", Commands.ExplorerCut),
        MenuItem.Action("&Copy", Commands.ExplorerCopy),
        MenuItem.Action("&Paste", Commands.ExplorerPaste),
        MenuItem.Separator,
        MenuItem.Action("Re&name", Commands.ExplorerRename),
        MenuItem.Action("&Delete", Commands.ExplorerDelete),
        MenuItem.Action("Delete Per&manently", Commands.ExplorerDeletePermanently),
    ];

    // The tree's empty space.
    public static MenuItem ExplorerSpace { get; } = MenuItem.Submenu("Explorer Space",
        MenuItem.Action("New &File...", Commands.ExplorerNewFile),
        MenuItem.Action("New F&older...", Commands.ExplorerNewFolder),
        MenuItem.Separator,
        MenuItem.Action("&Paste", Commands.ExplorerPaste));

    public static MenuItem Tab(string tabId, bool isPinned) => MenuItem.Submenu("Tab",
        MenuItem.Action("New &Tab", Commands.NewTab, argument: tabId),
        MenuItem.Separator,
        MenuItem.Action("Close &All Tabs", Commands.CloseAllTabs, argument: tabId),
        MenuItem.Action("Close &Other Tabs", Commands.CloseOtherTabs, argument: tabId),
        MenuItem.Action("Close Tabs to the &Right", Commands.CloseTabsToTheRight, argument: tabId),
        MenuItem.Action("Close Tabs to the &Left", Commands.CloseTabsToTheLeft, argument: tabId),
        MenuItem.Action("Close U&npinned", Commands.CloseUnpinnedTabs, argument: tabId),
        MenuItem.Separator,
        isPinned ? MenuItem.Action("Un&pin Tab", Commands.UnpinTab, argument: tabId) : MenuItem.Action("&Pin Tab", Commands.PinTab, argument: tabId),
        MenuItem.Action("Dupli&cate Tab", Commands.DuplicateTab, argument: tabId),
        MenuItem.Action("&Select All Tabs"),
        MenuItem.Separator,
        MenuItem.Action("Split Ri&ght", Commands.SplitRight, argument: tabId),
        MenuItem.Action("Split Le&ft", Commands.SplitLeft, argument: tabId),
        MenuItem.Action("Split &Up", Commands.SplitUp, argument: tabId),
        MenuItem.Action("Split &Down", Commands.SplitDown, argument: tabId),
        MenuItem.Separator,
        MenuItem.Action("Move to New &Window", Commands.MoveToNewWindow, argument: tabId));

    public static readonly IReadOnlySet<string> SplitCommands =
        new HashSet<string> { Commands.SplitRight, Commands.SplitLeft, Commands.SplitUp, Commands.SplitDown };

    // Duplicate is for notes only, Project Settings, one tab per project, can't be split or moved, and a window's
    // only tab can't move to a new window.
    public static bool IsTabItemEnabled(MenuItem item, TabMenuState tab) => item.Command switch
    {
        null => false,
        Commands.DuplicateTab => tab.IsNote,
        Commands.MoveToNewWindow => tab.CanMoveToNewWindow,
        { } command when SplitCommands.Contains(command) => tab.CanSplit,
        _ => true,
    };

    private static MenuItem Sort { get; } = MenuItem.Submenu("&Sort",
        MenuItem.Action("&A-Z", Commands.SortAscending),
        MenuItem.Action("&Z-A", Commands.SortDescending));

    private static MenuItem ListSort { get; } = MenuItem.Submenu("&Sort",
        MenuItem.Submenu("&Shallow Sort",
            MenuItem.Action("&A-Z", Commands.SortListShallowAscending),
            MenuItem.Action("&Z-A", Commands.SortListShallowDescending)),
        MenuItem.Submenu("&Deep Sort",
            MenuItem.Action("&A-Z", Commands.SortListDeepAscending),
            MenuItem.Action("&Z-A", Commands.SortListDeepDescending)),
        MenuItem.Action("&Custom Sort...", Commands.SortListCustom));
}

// What the tab menu needs to know about the tab it's for.
public sealed record TabMenuState(bool IsNote, bool CanSplit, bool CanMoveToNewWindow);
