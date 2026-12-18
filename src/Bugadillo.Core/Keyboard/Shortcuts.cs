namespace Bugadillo.Core.Keyboard;

public static class Commands
{
    public const string Undo = "undo";
    public const string Redo = "redo";
    public const string Cut = "cut";
    public const string Copy = "copy";
    public const string Paste = "paste";
    public const string SelectAll = "selectAll";
    public const string ToggleComment = "toggleComment";
    public const string MoveLinesUp = "moveLinesUp";
    public const string MoveLinesDown = "moveLinesDown";
    public const string Find = "find";
    public const string Replace = "replace";
    public const string FindNext = "findNext";
    public const string FindPrevious = "findPrevious";
    public const string ZoomIn = "zoomIn";
    public const string ZoomOut = "zoomOut";
    public const string ZoomReset = "zoomReset";
    public const string Comment = "comment";
    public const string Uncomment = "uncomment";
    public const string ClearFormatting = "clearFormatting";
    public const string SortAscending = "sortAscending";
    public const string SortDescending = "sortDescending";
    public const string SortListShallowAscending = "sortListShallowAscending";
    public const string SortListShallowDescending = "sortListShallowDescending";
    public const string SortListDeepAscending = "sortListDeepAscending";
    public const string SortListDeepDescending = "sortListDeepDescending";
    public const string SortListCustom = "sortListCustom";
    public const string InsertTable = "insertTable";
    public const string InsertFootnote = "insertFootnote";
    public const string InsertBlockquote = "insertBlockquote";
    public const string TogglePreview = "togglePreview";
    public const string ToggleWordWrap = "toggleWordWrap";
    public const string ToggleStatusBar = "toggleStatusBar";
    public const string ToggleSpellcheck = "toggleSpellcheck";
    public const string ReplaceMisspelling = "replaceMisspelling";
    public const string AddToDictionary = "addToDictionary";
    public const string AddToProjectDictionary = "addToProjectDictionary";
    public const string IgnoreAllMisspellings = "ignoreAllMisspellings";
    public const string Exit = "exit";
    public const string NewNote = "newNote";
    public const string OpenFile = "openFile";
    public const string OpenRecentFile = "openRecentFile";
    public const string ClearRecentFiles = "clearRecentFiles";
    public const string Save = "save";
    public const string SaveAs = "saveAs";
    public const string SaveAll = "saveAll";
    public const string ToggleAutoSave = "toggleAutoSave";
    public const string ProjectSettings = "projectSettings";
    public const string OpenProject = "openProject";
    public const string OpenRecentProject = "openRecentProject";
    public const string ClearRecentProjects = "clearRecentProjects";
    public const string CloseProject = "closeProject";
    public const string ToggleExplorer = "toggleExplorer";
    public const string FocusExplorer = "focusExplorer";
    public const string ToggleShowAllFiles = "toggleShowAllFiles";
    public const string ExplorerNewFile = "explorerNewFile";
    public const string ExplorerNewFolder = "explorerNewFolder";
    public const string ExplorerCut = "explorerCut";
    public const string ExplorerCopy = "explorerCopy";
    public const string ExplorerPaste = "explorerPaste";
    public const string ExplorerRename = "explorerRename";
    public const string ExplorerDelete = "explorerDelete";
    public const string ExplorerDeletePermanently = "explorerDeletePermanently";
    public const string ExplorerUndo = "explorerUndo";
    public const string ExplorerRedo = "explorerRedo";
    public const string ExplorerSelectAll = "explorerSelectAll";
    public const string ExplorerEditAsPlainText = "explorerEditAsPlainText";
    public const string NewTab = "newTab";
    public const string NewWindow = "newWindow";
    public const string MoveToNewWindow = "moveToNewWindow";
    public const string CloseTab = "closeTab";
    public const string ReopenClosedTab = "reopenClosedTab";
    public const string NextTab = "nextTab";
    public const string PreviousTab = "previousTab";
    public const string NextRecentTab = "nextRecentTab";
    public const string PreviousRecentTab = "previousRecentTab";
    public const string CloseAllTabs = "closeAllTabs";
    public const string CloseOtherTabs = "closeOtherTabs";
    public const string CloseTabsToTheRight = "closeTabsToTheRight";
    public const string CloseTabsToTheLeft = "closeTabsToTheLeft";
    public const string CloseUnpinnedTabs = "closeUnpinnedTabs";
    public const string PinTab = "pinTab";
    public const string UnpinTab = "unpinTab";
    public const string DuplicateTab = "duplicateTab";
    public const string SplitRight = "splitRight";
    public const string SplitLeft = "splitLeft";
    public const string SplitUp = "splitUp";
    public const string SplitDown = "splitDown";
    public const string FocusGroup1 = "focusGroup1";
    public const string FocusGroup2 = "focusGroup2";
    public const string FocusGroup3 = "focusGroup3";
    public const string FocusGroup4 = "focusGroup4";
    public const string FocusGroup5 = "focusGroup5";
    public const string FocusGroup6 = "focusGroup6";
    public const string FocusGroup7 = "focusGroup7";
    public const string FocusGroup8 = "focusGroup8";
    public const string FocusGroupLeft = "focusGroupLeft";
    public const string FocusGroupRight = "focusGroupRight";
    public const string FocusGroupAbove = "focusGroupAbove";
    public const string FocusGroupBelow = "focusGroupBelow";

    // Ctrl + 1 to 8, in order.
    public static IReadOnlyList<string> FocusGroups { get; } =
        [FocusGroup1, FocusGroup2, FocusGroup3, FocusGroup4, FocusGroup5, FocusGroup6, FocusGroup7, FocusGroup8];
}

public sealed record ShortcutBinding(string Command, IReadOnlyList<string> Keys, string Label);

public sealed record ApplicationKeyChord(string Key, bool Control, bool Shift, bool Alt);

public sealed record ApplicationKeyBinding(string Command, string Key, bool Control, bool Shift, bool Alt, ApplicationKeyChord? Prefix = null);

// The one list of command shortcuts. Menus take their labels from here, and the editor and the application
// bind their keys from here. Plain navigation and editing keys (arrows, Home, Backspace) aren't commands and
// are bound in the editor's own keymap.
public static class Shortcuts
{
    public static IReadOnlyList<Shortcut> All { get; } =
    [
        new(Commands.Undo, ShortcutScope.Editor, [KeyChord.Ctrl("z")]),
        new(Commands.Redo, ShortcutScope.Editor, [KeyChord.Ctrl("y"), KeyChord.CtrlShift("z")]),
        new(Commands.Cut, ShortcutScope.Native, [KeyChord.Ctrl("x")]),
        new(Commands.Copy, ShortcutScope.Native, [KeyChord.Ctrl("c")]),
        new(Commands.Paste, ShortcutScope.Native, [KeyChord.Ctrl("v")]),
        new(Commands.SelectAll, ShortcutScope.Editor, [KeyChord.Ctrl("a")]),
        new(Commands.ToggleComment, ShortcutScope.Editor, [KeyChord.Ctrl("/")]),
        new(Commands.MoveLinesUp, ShortcutScope.Editor, [new KeyChord("ArrowUp", Alt: true)]),
        new(Commands.MoveLinesDown, ShortcutScope.Editor, [new KeyChord("ArrowDown", Alt: true)]),
        new(Commands.Find, ShortcutScope.Editor, [KeyChord.Ctrl("f")]),
        new(Commands.Replace, ShortcutScope.Editor, [KeyChord.Ctrl("h")]),
        new(Commands.FindNext, ShortcutScope.Editor, [new KeyChord("F3")]),
        new(Commands.FindPrevious, ShortcutScope.Editor, [new KeyChord("F3", Shift: true)]),
        new(Commands.ZoomIn, ShortcutScope.Application, [KeyChord.Ctrl("+"), KeyChord.Ctrl("=")]),
        new(Commands.ZoomOut, ShortcutScope.Application, [KeyChord.Ctrl("-")]),
        new(Commands.ZoomReset, ShortcutScope.Application, [KeyChord.Ctrl("0")]),
        new(Commands.Save, ShortcutScope.Application, [KeyChord.Ctrl("s")]),
        new(Commands.SaveAll, ShortcutScope.Application, [KeyChord.CtrlShift("s")]),
        new(Commands.NewTab, ShortcutScope.Application, [KeyChord.Ctrl("t"), KeyChord.Ctrl("n")]),
        new(Commands.NewWindow, ShortcutScope.Application, [KeyChord.CtrlShift("n")]),
        new(Commands.ToggleExplorer, ShortcutScope.Application, [KeyChord.CtrlShift("b")]),
        new(Commands.FocusExplorer, ShortcutScope.Application, [KeyChord.CtrlShift("e")]),
        new(Commands.CloseTab, ShortcutScope.Application, [KeyChord.Ctrl("w"), KeyChord.Ctrl("F4")]),
        new(Commands.ReopenClosedTab, ShortcutScope.Application, [KeyChord.CtrlShift("t")]),
        new(Commands.NextTab, ShortcutScope.Application, [KeyChord.Ctrl("PageDown")]),
        new(Commands.PreviousTab, ShortcutScope.Application, [KeyChord.Ctrl("PageUp")]),
        new(Commands.NextRecentTab, ShortcutScope.Application, [KeyChord.Ctrl("Tab")]),
        new(Commands.PreviousRecentTab, ShortcutScope.Application, [KeyChord.CtrlShift("Tab")]),
        new(Commands.SplitRight, ShortcutScope.Application, [KeyChord.Ctrl("\\")]),
        .. Commands.FocusGroups.Select((command, index) =>
            new Shortcut(command, ShortcutScope.Application, [KeyChord.Ctrl($"{index + 1}")])),
        GroupNeighbor(Commands.FocusGroupLeft, "ArrowLeft"),
        GroupNeighbor(Commands.FocusGroupRight, "ArrowRight"),
        GroupNeighbor(Commands.FocusGroupAbove, "ArrowUp"),
        GroupNeighbor(Commands.FocusGroupBelow, "ArrowDown"),
        new(Commands.ExplorerNewFile, ShortcutScope.Explorer, [KeyChord.Ctrl("n")]),
        new(Commands.ExplorerCut, ShortcutScope.Explorer, [KeyChord.Ctrl("x")]),
        new(Commands.ExplorerCopy, ShortcutScope.Explorer, [KeyChord.Ctrl("c")]),
        new(Commands.ExplorerPaste, ShortcutScope.Explorer, [KeyChord.Ctrl("v")]),
        new(Commands.ExplorerRename, ShortcutScope.Explorer, [new KeyChord("F2")]),
        new(Commands.ExplorerDelete, ShortcutScope.Explorer, [new KeyChord("Delete")]),
        new(Commands.ExplorerDeletePermanently, ShortcutScope.Explorer, [new KeyChord("Delete", Shift: true)]),
        new(Commands.ExplorerUndo, ShortcutScope.Explorer, [KeyChord.Ctrl("z")]),
        new(Commands.ExplorerRedo, ShortcutScope.Explorer, [KeyChord.Ctrl("y"), KeyChord.CtrlShift("z")]),
        new(Commands.ExplorerSelectAll, ShortcutScope.Explorer, [KeyChord.Ctrl("a")]),
    ];

    // Ctrl + K, then the arrow, with or without Ctrl still held.
    private static Shortcut GroupNeighbor(string command, string arrow) =>
        new(command, ShortcutScope.Application, [new KeyChord(arrow), KeyChord.Ctrl(arrow)], Prefix: KeyChord.Ctrl("k"));

    public static string? LabelFor(string command) => All.FirstOrDefault(shortcut => shortcut.Command == command)?.Label;

    // A file edited as plain text has no Markdown comments to toggle.
    public static IReadOnlyList<ShortcutBinding> EditorBindings(bool plainText = false) =>
        All.Where(shortcut => shortcut.Scope == ShortcutScope.Editor && !(plainText && shortcut.Command == Commands.ToggleComment))
            .Select(shortcut => new ShortcutBinding(shortcut.Command, shortcut.Chords.Select(chord => chord.CodeMirrorName).ToList(), shortcut.Label))
            .ToList();

    public static IReadOnlyList<ApplicationKeyBinding> ApplicationBindings() => KeyBindings(ShortcutScope.Application);

    public static IReadOnlyList<ApplicationKeyBinding> ExplorerBindings() => KeyBindings(ShortcutScope.Explorer);

    // The explorer command a key runs in the tree, or null.
    public static string? ExplorerCommandFor(string key, bool control, bool shift, bool alt) =>
        ExplorerBindings().FirstOrDefault(binding =>
            string.Equals(binding.Key, key, StringComparison.OrdinalIgnoreCase) && binding.Control == control && binding.Shift == shift && binding.Alt == alt)?.Command;

    private static IReadOnlyList<ApplicationKeyBinding> KeyBindings(ShortcutScope scope) =>
        All.Where(shortcut => shortcut.Scope == scope)
            .SelectMany(shortcut => shortcut.Chords.Select(chord =>
                new ApplicationKeyBinding(shortcut.Command, chord.Key, chord.Control, chord.Shift, chord.Alt, PrefixOf(shortcut))))
            .ToList();

    private static ApplicationKeyChord? PrefixOf(Shortcut shortcut) => shortcut.Prefix is { } prefix
        ? new ApplicationKeyChord(prefix.Key, prefix.Control, prefix.Shift, prefix.Alt)
        : null;
}
