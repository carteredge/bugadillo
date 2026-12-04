import { describe, expect, it, vi } from "vitest";
import { EditorView } from "@codemirror/view";
import { createEditor } from "../src/editor.js";
import { fakeDotnet, shortcuts } from "./helpers.js";

const options = { footnoteCleanupDelay: 100, shortcuts, findMatchCountLimit: 1000, dragThreshold: 4, dragScrollMargin: 24 };

function mount(text) {
    const parent = document.createElement("div");
    document.body.append(parent);
    return { parent, editor: createEditor(parent, text, fakeDotnet(), options) };
}

describe("createEditor", () => {
    it("shows the note and returns its text", () => {
        const { parent, editor } = mount("# Title\n\nBody");

        expect(parent.querySelector(".cm-content").getAttribute("aria-label")).toBe("Note text");
        expect(parent.querySelector(".cm-content").getAttribute("spellcheck")).toBe("false");
        expect(editor.getText()).toBe("# Title\n\nBody");
    });

    it("focuses, remeasures, and removes itself", () => {
        const { parent, editor } = mount("Body");
        const focus = vi.spyOn(EditorView.prototype, "focus");
        const requestMeasure = vi.spyOn(EditorView.prototype, "requestMeasure");

        editor.focus();
        editor.remeasure();
        editor.destroy();

        expect(focus).toHaveBeenCalled();
        expect(requestMeasure).toHaveBeenCalled();
        expect(parent.querySelector(".cm-editor")).toBeNull();
    });

    it("includes the line selection margin", () => {
        const { parent } = mount("Body");

        expect(parent.querySelector(".bd-line-select-margin")).not.toBeNull();
    });
});
