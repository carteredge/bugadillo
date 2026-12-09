import {
    cursorCharLeft, cursorCharRight, cursorDocEnd, cursorDocStart, cursorGroupLeft, cursorGroupRight,
    cursorLineBoundaryBackward, cursorLineBoundaryForward, cursorLineDown, cursorLineUp, cursorPageDown, cursorPageUp,
    deleteCharBackward, deleteCharForward, deleteGroupBackward, deleteGroupForward, indentLess, indentMore,
    insertNewlineAndIndent, selectCharLeft, selectCharRight, selectDocEnd,
    selectDocStart, selectGroupLeft, selectGroupRight, selectLineBoundaryBackward, selectLineBoundaryForward,
    selectLineDown, selectLineUp, selectPageDown, selectPageUp,
} from "@codemirror/commands";
import { closeFind, findBarEditedDocument } from "./findPanel.js";

// Plain movement and editing keys. These are listed explicitly instead of using CodeMirror's defaultKeymap,
// which also binds keys the app needs for other things, such as Alt + letter for menus and Ctrl + I.
const navigationKeymap = [
    { key: "ArrowLeft", run: cursorCharLeft, shift: selectCharLeft, preventDefault: true },
    { key: "ArrowRight", run: cursorCharRight, shift: selectCharRight, preventDefault: true },
    { key: "ArrowUp", run: cursorLineUp, shift: selectLineUp, preventDefault: true },
    { key: "ArrowDown", run: cursorLineDown, shift: selectLineDown, preventDefault: true },
    { key: "Ctrl-ArrowLeft", run: cursorGroupLeft, shift: selectGroupLeft, preventDefault: true },
    { key: "Ctrl-ArrowRight", run: cursorGroupRight, shift: selectGroupRight, preventDefault: true },
    { key: "Home", run: cursorLineBoundaryBackward, shift: selectLineBoundaryBackward, preventDefault: true },
    { key: "End", run: cursorLineBoundaryForward, shift: selectLineBoundaryForward, preventDefault: true },
    { key: "Ctrl-Home", run: cursorDocStart, shift: selectDocStart },
    { key: "Ctrl-End", run: cursorDocEnd, shift: selectDocEnd },
    { key: "PageUp", run: cursorPageUp, shift: selectPageUp },
    { key: "PageDown", run: cursorPageDown, shift: selectPageDown },
    { key: "Enter", run: insertNewlineAndIndent, shift: insertNewlineAndIndent },
    { key: "Backspace", run: deleteCharBackward, shift: deleteCharBackward, preventDefault: true },
    { key: "Delete", run: deleteCharForward, preventDefault: true },
    { key: "Ctrl-Backspace", run: deleteGroupBackward, preventDefault: true },
    { key: "Ctrl-Delete", run: deleteGroupForward, preventDefault: true },
    { key: "Tab", run: indentMore, shift: indentLess },
    { key: "Escape", run: closeFind, scope: "editor search-panel" },
];

const searchScope = "editor search-panel";
const findBarCommands = new Set(["find", "replace", "findNext", "findPrevious"]);
const historyCommands = new Set(["undo", "redo"]);

// In the find bar, undo and redo act on the document after a replace, and on the focused field after typing in it.
// The find bar binding must not prevent the default, or the field's own undo would be blocked too.
function documentHistory(command) {
    return [
        { run: command },
        { run: view => findBarEditedDocument(view) && command(view), scope: "search-panel", preventDefault: false },
    ];
}

function bindingsFor(name, command) {
    if (historyCommands.has(name)) {
        return documentHistory(command);
    }

    return [{ run: command, scope: findBarCommands.has(name) ? searchScope : undefined }];
}

// The command shortcuts come from the C# shortcut registry, the same list menus take their labels from.
function commandKeymap(shortcuts, commands) {
    return shortcuts.flatMap(shortcut => {
        const command = commands[shortcut.command];
        if (!command) {
            console.error(`The editor has no handler for the "${shortcut.command}" shortcut.`);
            return [];
        }

        return bindingsFor(shortcut.command, command).flatMap(binding => shortcut.keys.map(key => ({ preventDefault: true, ...binding, key })));
    });
}

export function shortcutLabels(shortcuts) {
    return Object.fromEntries(shortcuts.map(shortcut => [shortcut.command, shortcut.label]));
}

export function editorKeymap(shortcuts, commands) {
    return [...commandKeymap(shortcuts, commands), ...navigationKeymap];
}
