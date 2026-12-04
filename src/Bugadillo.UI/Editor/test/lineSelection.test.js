import { describe, expect, it, vi } from "vitest";
import { lineSelectionMargin, selectLines, startLineSelection } from "../src/lineSelection.js";
import { createView, mouse, select } from "./helpers.js";

const text = "first\nsecond\nthird";

function lineBlock(view, number) {
    const line = view.state.doc.line(number);
    return { from: line.from, to: line.to };
}

function selection(view) {
    const { anchor, head } = view.state.selection.main;
    return { anchor, head };
}

describe("selectLines", () => {
    it("selects whole lines with their line breaks, forwards", () => {
        const view = createView(text);

        selectLines(view, lineBlock(view, 1), lineBlock(view, 2));

        expect(selection(view)).toEqual({ anchor: 0, head: 13 });
    });

    it("selects backwards from the end of the anchor line", () => {
        const view = createView(text);

        selectLines(view, lineBlock(view, 2), lineBlock(view, 1));

        expect(selection(view)).toEqual({ anchor: 13, head: 0 });
    });

    it("stops at the end of the note on the last line", () => {
        const view = createView(text);

        selectLines(view, lineBlock(view, 3), lineBlock(view, 3));

        expect(selection(view)).toEqual({ anchor: 13, head: 18 });
    });
});

describe("startLineSelection", () => {
    it("ignores buttons other than the main one", () => {
        const view = createView(text);

        expect(startLineSelection(view, lineBlock(view, 1), new MouseEvent("mousedown", { button: 2 }))).toBe(false);
        expect(view.state.selection.main.empty).toBe(true);
    });

    it("selects the clicked line", () => {
        const view = createView(text);

        expect(startLineSelection(view, lineBlock(view, 2), new MouseEvent("mousedown", { cancelable: true }))).toBe(true);
        mouse(document, "mouseup");

        expect(selection(view)).toEqual({ anchor: 6, head: 13 });
    });

    it("extends from the current selection's anchor with Shift", () => {
        const view = createView(text);
        select(view, 1);

        startLineSelection(view, lineBlock(view, 3), new MouseEvent("mousedown", { shiftKey: true }));
        mouse(document, "mouseup");

        expect(selection(view)).toEqual({ anchor: 0, head: 18 });
    });

    it("extends line by line while dragging, until the button is released", () => {
        const view = createView(text);
        const blockAtHeight = vi.spyOn(view, "lineBlockAtHeight");

        startLineSelection(view, lineBlock(view, 1), new MouseEvent("mousedown"));
        blockAtHeight.mockReturnValue(lineBlock(view, 2));
        mouse(document, "mousemove");
        expect(selection(view)).toEqual({ anchor: 0, head: 13 });

        mouse(document, "mouseup");
        blockAtHeight.mockReturnValue(lineBlock(view, 3));
        mouse(document, "mousemove");
        expect(selection(view)).toEqual({ anchor: 0, head: 13 });
    });
});

describe("lineSelectionMargin", () => {
    it("adds the margin to the editor", () => {
        const view = createView(text, [lineSelectionMargin]);

        expect(view.dom.querySelector(".bd-line-select-margin")).not.toBeNull();
    });
});
