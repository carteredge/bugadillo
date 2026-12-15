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
    public const string NewTab = "newTab";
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
}

public sealed record ShortcutBinding(string Command, IReadOnlyList<string> Keys, string Label);

public sealed record ApplicationKeyBinding(string Command, string Key, bool Control, bool Shift, bool Alt);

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
        new(Commands.CloseTab, ShortcutScope.Application, [KeyChord.Ctrl("w"), KeyChord.Ctrl("F4")]),
        new(Commands.ReopenClosedTab, ShortcutScope.Application, [KeyChord.CtrlShift("t")]),
        new(Commands.NextTab, ShortcutScope.Application, [KeyChord.Ctrl("PageDown")]),
        new(Commands.PreviousTab, ShortcutScope.Application, [KeyChord.Ctrl("PageUp")]),
        new(Commands.NextRecentTab, ShortcutScope.Application, [KeyChord.Ctrl("Tab")]),
        new(Commands.PreviousRecentTab, ShortcutScope.Application, [KeyChord.CtrlShift("Tab")]),
    ];

    public static string? LabelFor(string command) => All.FirstOrDefault(shortcut => shortcut.Command == command)?.Label;

    public static IReadOnlyList<ShortcutBinding> EditorBindings() =>
        All.Where(shortcut => shortcut.Scope == ShortcutScope.Editor)
            .Select(shortcut => new ShortcutBinding(shortcut.Command, shortcut.Chords.Select(chord => chord.CodeMirrorName).ToList(), shortcut.Label))
            .ToList();

    public static IReadOnlyList<ApplicationKeyBinding> ApplicationBindings() =>
        All.Where(shortcut => shortcut.Scope == ShortcutScope.Application)
            .SelectMany(shortcut => shortcut.Chords.Select(chord =>
                new ApplicationKeyBinding(shortcut.Command, chord.Key, chord.Control, chord.Shift, chord.Alt)))
            .ToList();
}
