import { moveLineDown, moveLineUp, redo, selectAll, undo } from "@codemirror/commands";
import { findNext, findPrevious } from "@codemirror/search";
import { textCommand } from "./textCommands.js";
import { copyToClipboard, cutToClipboard, pasteFromClipboard } from "./clipboard.js";
import { openFind, openReplace } from "./findPanel.js";
import { insertFootnote } from "./footnotes.js";
import { toggleWordWrap } from "./wordWrap.js";

// Every editor command, by the names in the C# Commands class. Keyboard shortcuts and menus both run these.
// A command takes the view and, for some, arguments from the menu or toolbar.
export function editorCommands(dotnet) {
    return {
        undo,
        redo,
        selectAll,
        moveLinesUp: moveLineUp,
        moveLinesDown: moveLineDown,
        cut: cutToClipboard(dotnet),
        copy: copyToClipboard(dotnet),
        paste: pasteFromClipboard(dotnet),
        toggleComment: textCommand(dotnet, "ToggleComment", "input.comment"),
        comment: textCommand(dotnet, "Comment", "input.comment"),
        uncomment: textCommand(dotnet, "Uncomment", "input.comment"),
        clearFormatting: textCommand(dotnet, "ClearFormatting", "input.clearFormatting"),
        sortAscending: textCommand(dotnet, "Sort", "input.sort", false),
        sortDescending: textCommand(dotnet, "Sort", "input.sort", true),
        sortListShallowAscending: textCommand(dotnet, "SortList", "input.sort", false, 1),
        sortListShallowDescending: textCommand(dotnet, "SortList", "input.sort", true, 1),
        sortListDeepAscending: textCommand(dotnet, "SortList", "input.sort", false, null),
        sortListDeepDescending: textCommand(dotnet, "SortList", "input.sort", true, null),
        sortListCustom: textCommand(dotnet, "SortListCustom", "input.sort"),
        insertBlockquote: textCommand(dotnet, "AddBlockquote", "input.blockquote"),
        insertTable: (view, size) => textCommand(dotnet, "InsertTable", "input.table", size?.rows ?? null, size?.columns ?? null)(view),
        insertFootnote: view => {
            const position = view.state.selection.main.to;
            insertFootnote(view, dotnet, position, position);
            return true;
        },
        find: openFind,
        replace: openReplace,
        findNext,
        findPrevious,
        toggleWordWrap,
    };
}
