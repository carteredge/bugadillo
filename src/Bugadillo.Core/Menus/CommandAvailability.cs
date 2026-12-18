using Bugadillo.Core.Display;
using Bugadillo.Core.Keyboard;
using Bugadillo.Core.Markdown;

namespace Bugadillo.Core.Menus;

// What the editor reports when a menu opens. Names match the editor's JavaScript snapshot.
public sealed record EditorSnapshot(string Text, int SelectionFrom, int SelectionTo, int UndoDepth, int RedoDepth, bool WordWrap);

// Reason, when given, is shown as the item's tooltip.
public sealed record CommandStatus(bool Enabled, bool? Checked = null, string? Reason = null);

// The open note's file, and the window's project, for the File menu. HasProject: the note is in an open project, so it
// has project settings.
public sealed record FileStatus(bool IsReadOnly, bool AutoSave, bool HasProject = false, bool IsProjectOpen = false)
{
    public const string ReadOnlyReason = "This file isn't UTF-8, so it can only be saved with Save As";

    public static FileStatus Default { get; } = new(IsReadOnly: false, AutoSave: false);
}

// IsOtherPage: the active tab shows a page other than a note (the new-tab page or Project Settings).
// Spellcheck: whether the note is checked, by its own setting or the project's.
// CanSplit: false for Project Settings, which is one tab per project.
// IsPlainText: the file is edited as plain text, with no preview, Markdown formatting, or spellcheck.
public sealed record EditorState(
    bool IsPreview,
    bool CanUndo,
    bool CanRedo,
    bool CanComment,
    bool CanUncomment,
    bool WordWrap,
    bool IsInList = false,
    bool IsOtherPage = false,
    bool Spellcheck = false,
    bool CanSplit = true,
    bool IsPlainText = false)
{
    public static EditorState Unavailable { get; } = new(IsPreview: false, CanUndo: false, CanRedo: false, CanComment: false, CanUncomment: false, WordWrap: true);

    public static EditorState From(EditorSnapshot snapshot, bool isPreview) => new(
        isPreview,
        snapshot.UndoDepth > 0,
        snapshot.RedoDepth > 0,
        HtmlComments.Comment(snapshot.Text, snapshot.SelectionFrom, snapshot.SelectionTo) is not null,
        HtmlComments.Uncomment(snapshot.Text, snapshot.SelectionFrom, snapshot.SelectionTo) is not null,
        snapshot.WordWrap,
        LineSorter.IsInList(snapshot.Text, snapshot.SelectionFrom, snapshot.SelectionTo));
}

// Whether each command can run, and the state of toggles, for menus and toolbar buttons.
public static class CommandAvailability
{
    private static readonly HashSet<string> TextCommands =
    [
        Commands.Undo, Commands.Redo, Commands.Cut, Commands.Copy, Commands.Paste, Commands.SelectAll,
        Commands.ClearFormatting, Commands.Comment, Commands.Uncomment, Commands.ToggleComment,
        Commands.Find, Commands.FindNext, Commands.FindPrevious, Commands.Replace,
        Commands.SortAscending, Commands.SortDescending,
        Commands.SortListShallowAscending, Commands.SortListShallowDescending,
        Commands.SortListDeepAscending, Commands.SortListDeepDescending, Commands.SortListCustom,
        Commands.InsertTable, Commands.InsertFootnote, Commands.InsertBlockquote,
    ];

    // Commands that read or write Markdown, which a file edited as plain text doesn't have.
    private static readonly HashSet<string> MarkdownCommands =
    [
        Commands.TogglePreview, Commands.ToggleSpellcheck, Commands.ClearFormatting, Commands.Comment, Commands.Uncomment,
        Commands.ToggleComment, Commands.SortListShallowAscending, Commands.SortListShallowDescending,
        Commands.SortListDeepAscending, Commands.SortListDeepDescending, Commands.SortListCustom,
        Commands.InsertTable, Commands.InsertFootnote, Commands.InsertBlockquote,
    ];

    public static CommandStatus For(string command, EditorState editor, WindowLayout layout, FileStatus? file = null)
    {
        file ??= FileStatus.Default;
        return command switch
        {
            _ when editor.IsPlainText && MarkdownCommands.Contains(command) => new(false),
            Commands.TogglePreview => new(!editor.IsOtherPage, editor.IsPreview),
            Commands.ToggleWordWrap => new(true, editor.WordWrap),
            Commands.ToggleSpellcheck => new(!editor.IsOtherPage, editor.Spellcheck),
            Commands.ToggleStatusBar => new(true, layout.StatusBarVisible),
            Commands.ToggleExplorer => new(true, layout.ExplorerVisible),
            Commands.ToggleShowAllFiles => new(true, layout.ShowAllFiles),
            Commands.CloseProject => new(file.IsProjectOpen),
            Commands.ToggleAutoSave => new(true, file.AutoSave),
            _ when ContextMenus.SplitCommands.Contains(command) => new(editor.CanSplit),
            Commands.Save or Commands.SaveAs or Commands.ProjectSettings when editor.IsOtherPage => new(false),
            Commands.ProjectSettings => new(file.HasProject),
            Commands.Save => new(!file.IsReadOnly, Reason: file.IsReadOnly ? FileStatus.ReadOnlyReason : null),
            _ when TextCommands.Contains(command) && (editor.IsPreview || editor.IsOtherPage) => new(false),
            Commands.Undo => new(editor.CanUndo),
            Commands.Redo => new(editor.CanRedo),
            Commands.Comment => new(editor.CanComment),
            Commands.Uncomment => new(editor.CanUncomment),
            _ => new(true),
        };
    }

    public static bool IsEnabled(MenuItem item, EditorState editor, WindowLayout layout, FileStatus? file = null) => item.Kind switch
    {
        MenuItemKind.Separator or MenuItemKind.Message => false,
        MenuItemKind.Submenu => item.Items.Any(child => child.Kind == MenuItemKind.Message || IsEnabled(child, editor, layout, file)),
        _ => item.Command is not null && For(item.Command, editor, layout, file).Enabled,
    };
}
