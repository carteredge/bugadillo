using Bugadillo.Core.Display;
using Bugadillo.Core.Keyboard;
using Bugadillo.Core.Markdown;

namespace Bugadillo.Core.Menus;

// What the editor reports when a menu opens. Names match the editor's JavaScript snapshot.
public sealed record EditorSnapshot(string Text, int SelectionFrom, int SelectionTo, int UndoDepth, int RedoDepth, bool WordWrap);

public sealed record CommandStatus(bool Enabled, bool? Checked = null);

public sealed record EditorState(bool IsPreview, bool CanUndo, bool CanRedo, bool CanComment, bool CanUncomment, bool WordWrap, bool IsInList = false)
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

    public static CommandStatus For(string command, EditorState editor, WindowLayout layout) => command switch
    {
        Commands.TogglePreview => new(true, editor.IsPreview),
        Commands.ToggleWordWrap => new(true, editor.WordWrap),
        Commands.ToggleStatusBar => new(true, layout.StatusBarVisible),
        _ when TextCommands.Contains(command) && editor.IsPreview => new(false),
        Commands.Undo => new(editor.CanUndo),
        Commands.Redo => new(editor.CanRedo),
        Commands.Comment => new(editor.CanComment),
        Commands.Uncomment => new(editor.CanUncomment),
        _ => new(true),
    };

    public static bool IsEnabled(MenuItem item, EditorState editor, WindowLayout layout) => item.Kind switch
    {
        MenuItemKind.Separator => false,
        MenuItemKind.Submenu => item.Items.Any(child => IsEnabled(child, editor, layout)),
        _ => item.Command is not null && For(item.Command, editor, layout).Enabled,
    };
}
