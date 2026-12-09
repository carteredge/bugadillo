using Bugadillo.Core.Keyboard;

namespace Bugadillo.Core.Menus;

// Right-click menus. Each is a submenu whose items are the menu's contents, so MenuNavigator can treat it as a
// menu bar with one menu.
public static class ContextMenus
{
    // The editor's menu. Sort offers A-Z and Z-A, which sort every level; inside a list it offers shallow, deep,
    // and custom sorts of that list instead.
    public static MenuItem Editor(bool isInList) => MenuItem.Submenu("Editor",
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
        isInList ? ListSort : Sort);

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
