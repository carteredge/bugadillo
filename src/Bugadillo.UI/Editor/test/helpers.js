import { vi } from "vitest";
import { EditorSelection, EditorState } from "@codemirror/state";
import { EditorView } from "@codemirror/view";

export function createView(doc, extensions = [], selection = undefined) {
    const parent = document.createElement("div");
    document.body.append(parent);
    return new EditorView({ parent, state: EditorState.create({ doc, extensions, selection }) });
}

export function select(view, anchor, head = anchor, userEvent = "select") {
    view.dispatch({ selection: EditorSelection.single(anchor, head), userEvent });
}

// Stands in for a note's central copy of its text in C# (SharedText): pushes are accepted only on the latest
// version, and pulls return the updates since a version.
export function fakeAuthority() {
    const updates = [];
    return {
        updates,
        PushUpdates: (version, pushed) => {
            if (version !== updates.length) {
                return false;
            }

            updates.push(...pushed);
            return true;
        },
        PullUpdates: version => updates.slice(version),
    };
}

// Stands in for the .NET object reference; each method returns what the handler returns, asynchronously. Editors
// sync with a fake central copy unless a test gives its own handlers for that.
export function fakeDotnet(handlers = {}) {
    const all = { ...fakeAuthority(), ...handlers };
    return {
        invokeMethodAsync: vi.fn(async (method, ...args) => all[method]?.(...args)),
    };
}

export function settle() {
    return new Promise(resolve => setTimeout(resolve, 0));
}

export function key(target, keyName, options = {}) {
    const event = new KeyboardEvent("keydown", { key: keyName, bubbles: true, cancelable: true, ...options });
    target.dispatchEvent(event);
    return event;
}

export function mouse(target, type, options = {}) {
    const event = new MouseEvent(type, { bubbles: true, cancelable: true, button: 0, ...options });
    target.dispatchEvent(event);
    return event;
}

export const shortcuts = [
    { command: "undo", keys: ["Ctrl-z"], label: "Ctrl+Z" },
    { command: "redo", keys: ["Ctrl-y", "Ctrl-Shift-z"], label: "Ctrl+Y" },
    { command: "selectAll", keys: ["Ctrl-a"], label: "Ctrl+A" },
    { command: "toggleComment", keys: ["Ctrl-/"], label: "Ctrl+/" },
    { command: "moveLinesUp", keys: ["Alt-ArrowUp"], label: "Alt+Up" },
    { command: "moveLinesDown", keys: ["Alt-ArrowDown"], label: "Alt+Down" },
    { command: "find", keys: ["Ctrl-f"], label: "Ctrl+F" },
    { command: "replace", keys: ["Ctrl-h"], label: "Ctrl+H" },
    { command: "findNext", keys: ["F3"], label: "F3" },
    { command: "findPrevious", keys: ["Shift-F3"], label: "Shift+F3" },
];
