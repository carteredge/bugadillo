using Bugadillo.Core.Keyboard;

namespace Bugadillo.Core.Menus;

// The menus from concept.md's "Header Toolbars" section. Items without a command are placeholders until their
// task builds them.
public static class MenuBar
{
    private const int NumberedAccessKeys = 9;

    public static IReadOnlyList<MenuItem> Menus { get; } = Create([], []);

    public static IReadOnlyList<MenuItem> Create(IReadOnlyList<string> recentFiles, IReadOnlyList<string> recentProjects) =>
    [
        MenuItem.Submenu("&File",
            MenuItem.Action("New Ta&b", Commands.NewTab),
            MenuItem.Action("&New Note", Commands.NewNote),
            MenuItem.Action("New from &Template..."),
            MenuItem.Action("New V&iew"),
            MenuItem.Action("New Fol&der"),
            MenuItem.Action("New &Window", Commands.NewWindow),
            MenuItem.Separator,
            MenuItem.Action("&Open File...", Commands.OpenFile),
            MenuItem.Action("Open Project/&Folder...", Commands.OpenProject),
            MenuItem.Submenu("Open &Recent File", RecentItems(recentFiles, Commands.OpenRecentFile, "No recent files", "&Clear Recent Files", Commands.ClearRecentFiles)),
            MenuItem.Submenu("Open Recent Pro&ject", RecentItems(recentProjects, Commands.OpenRecentProject, "No recent projects", "&Clear Recent Projects", Commands.ClearRecentProjects)),
            MenuItem.Separator,
            MenuItem.Action("&Save", Commands.Save),
            MenuItem.Action("Save &As...", Commands.SaveAs),
            MenuItem.Action("Sa&ve All", Commands.SaveAll),
            MenuItem.Toggle("A&uto Save", Commands.ToggleAutoSave),
            MenuItem.Separator,
            MenuItem.Submenu("&Export File",
                MenuItem.Action("&HTML"),
                MenuItem.Action("&PDF"),
                MenuItem.Action("&Word (docx)"),
                MenuItem.Action("&CSV"),
                MenuItem.Action("E&xcel (xlsx)")),
            MenuItem.Submenu("Export Pro&ject",
                MenuItem.Action("&HTML"),
                MenuItem.Action("&PDF"),
                MenuItem.Action("&Word (docx)")),
            MenuItem.Action("&Print"),
            MenuItem.Separator,
            MenuItem.Action("Project Setting&s", Commands.ProjectSettings),
            MenuItem.Action("App Settin&gs"),
            MenuItem.Separator,
            MenuItem.Action("&Close File", Commands.CloseTab),
            MenuItem.Action("C&lose Project", Commands.CloseProject),
            MenuItem.Action("E&xit", Commands.Exit)),
        MenuItem.Submenu("&Edit",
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
            MenuItem.Action("F&ind", Commands.Find),
            MenuItem.Action("Find Ne&xt", Commands.FindNext),
            MenuItem.Action("Find Pre&vious", Commands.FindPrevious),
            MenuItem.Action("R&eplace", Commands.Replace),
            MenuItem.Separator,
            MenuItem.Action("Select &All", Commands.SelectAll),
            MenuItem.Submenu("&Sort",
                MenuItem.Action("&A-Z", Commands.SortAscending),
                MenuItem.Action("&Z-A", Commands.SortDescending))),
        MenuItem.Submenu("&Insert",
            MenuItem.Action("&Table...", Commands.InsertTable),
            MenuItem.Action("&Footnote", Commands.InsertFootnote),
            MenuItem.Action("&Blockquote", Commands.InsertBlockquote)),
        MenuItem.Submenu("&View",
            MenuItem.Action("Zoom &In", Commands.ZoomIn),
            MenuItem.Action("Zoom &Out", Commands.ZoomOut),
            MenuItem.Action("&Zoom 100%", Commands.ZoomReset),
            MenuItem.Separator,
            MenuItem.Toggle("Project &Explorer", Commands.ToggleExplorer),
            MenuItem.Toggle("Show &All Files", Commands.ToggleShowAllFiles),
            MenuItem.Toggle("&Status Bar", Commands.ToggleStatusBar),
            MenuItem.Toggle("&Word Wrap", Commands.ToggleWordWrap),
            MenuItem.Toggle("S&pellcheck", Commands.ToggleSpellcheck),
            MenuItem.Separator,
            MenuItem.Submenu("Spli&t",
                MenuItem.Action("Split &Right", Commands.SplitRight),
                MenuItem.Action("Split &Left", Commands.SplitLeft),
                MenuItem.Action("Split &Up", Commands.SplitUp),
                MenuItem.Action("Split &Down", Commands.SplitDown))),
    ];

    // Recent files or projects: numbered from 1, with 1 to 9 as access keys, then the item that clears the list. An
    // empty list says so.
    private static MenuItem[] RecentItems(IReadOnlyList<string> paths, string openCommand, string emptyMessage, string clearLabel, string clearCommand)
    {
        if (paths.Count == 0)
        {
            return [MenuItem.Message(emptyMessage)];
        }

        var items = paths.Select((path, index) => MenuItem.Action(
            (index < NumberedAccessKeys ? "&" : "") + $"{index + 1} {MenuItem.Literal(path)}",
            openCommand,
            argument: path));
        return [.. items, MenuItem.Separator, MenuItem.Action(clearLabel, clearCommand)];
    }
}
