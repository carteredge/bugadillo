import { describe, expect, it, vi } from "vitest";
import { history } from "@codemirror/commands";
import { editorKeymap, shortcutLabels } from "../src/keymap.js";
import { editorCommands } from "../src/commands.js";
import { findPanel, openFind } from "../src/findPanel.js";
import { createView, fakeDotnet, shortcuts } from "./helpers.js";

function binding(keymap, key) {
    return keymap.find(entry => entry.key === key);
}

describe("shortcutLabels", () => {
    it("maps each command to its label", () => {
        expect(shortcutLabels(shortcuts)).toMatchObject({ undo: "Ctrl+Z", findNext: "F3", findPrevious: "Shift+F3" });
    });
});

describe("editorKeymap", () => {
    it("binds every key of every command and prevents the browser's default", () => {
        const keymap = editorKeymap(shortcuts, editorCommands(fakeDotnet()));

        for (const key of ["Ctrl-y", "Ctrl-Shift-z", "Ctrl-/", "F3"]) {
            expect(binding(keymap, key)).toMatchObject({ preventDefault: true });
        }
    });

    it("lets find commands run from the find bar too", () => {
        const keymap = editorKeymap(shortcuts, editorCommands(fakeDotnet()));

        expect(binding(keymap, "Ctrl-f").scope).toBe("editor search-panel");
        expect(binding(keymap, "Escape").scope).toBe("editor search-panel");
        expect(binding(keymap, "Ctrl-a").scope).toBeUndefined();
    });

    it("includes the movement and editing keys", () => {
        const keys = editorKeymap(shortcuts, editorCommands(fakeDotnet())).map(entry => entry.key);

        expect(keys).toEqual(expect.arrayContaining(["ArrowLeft", "Ctrl-Home", "Enter", "Tab", "Ctrl-Backspace"]));
    });

    it("leaves out keys CodeMirror's default keymap would have taken", () => {
        const keys = editorKeymap(shortcuts, editorCommands(fakeDotnet())).map(entry => entry.key);

        expect(keys).not.toEqual(expect.arrayContaining(["Alt-l"]));
        expect(keys).not.toContain("Mod-i");
    });

    it("reports and skips a command with no handler", () => {
        const error = vi.spyOn(console, "error").mockImplementation(() => {});

        const keymap = editorKeymap([{ command: "unknown", keys: ["Ctrl-q"], label: "Ctrl+Q" }], editorCommands(fakeDotnet()));

        expect(binding(keymap, "Ctrl-q")).toBeUndefined();
        expect(error).toHaveBeenCalledWith(expect.stringContaining("unknown"));
    });
});

describe("undo and redo", () => {
    function setUp() {
        const keymap = editorKeymap(shortcuts, editorCommands(fakeDotnet()));
        const view = createView("text", [history(), findPanel({}, fakeDotnet(), 1000)]);
        view.dispatch({ changes: { from: 4, insert: " more" } });
        const inEditor = key => keymap.find(entry => entry.key === key && entry.scope === undefined);
        const inFindBar = key => keymap.find(entry => entry.key === key && entry.scope === "search-panel");
        return { view, inEditor, inFindBar };
    }

    it("act on the note in the editor", () => {
        const { view, inEditor } = setUp();

        expect(inEditor("Ctrl-z").run(view)).toBe(true);
        expect(view.state.doc.toString()).toBe("text");
        expect(inEditor("Ctrl-y").run(view)).toBe(true);
        expect(view.state.doc.toString()).toBe("text more");
        expect(inEditor("Ctrl-z").preventDefault).toBe(true);
    });

    it("leave the find bar's fields to their own undo until the bar has edited the note", () => {
        const { view, inFindBar } = setUp();
        openFind(view);

        expect(inFindBar("Ctrl-z").run(view)).toBe(false);
        expect(inFindBar("Ctrl-z").preventDefault).toBe(false);
        expect(inFindBar("Ctrl-Shift-z").preventDefault).toBe(false);
        expect(view.state.doc.toString()).toBe("text more");
    });
});
