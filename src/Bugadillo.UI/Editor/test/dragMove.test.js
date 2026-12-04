import { describe, expect, it, vi } from "vitest";
import { history, undo } from "@codemirror/commands";
import { dragMove, dropText, edgeDepth, pressedInSelection, trackDrag } from "../src/dragMove.js";
import { createView, key, mouse, select } from "./helpers.js";

const settings = { dragThreshold: 4, scrollMargin: 24 };

// jsdom has no layout, so a pointer position is given directly as the document position it is over (clientX),
// and the edges of each character are at clientX = position (left) and position + 1 (right).
function viewWithPositions(doc, extensions = []) {
    const view = createView(doc, [history(), dragMove(settings), ...extensions]);
    vi.spyOn(view, "posAtCoords").mockImplementation(({ x }) => Math.min(Math.max(Math.round(x), 0), view.state.doc.length));
    vi.spyOn(view, "coordsAtPos").mockImplementation((position, side) => {
        const left = side < 0 ? position - 1 : position;
        return { left, right: left + 1, top: 0, bottom: 10 };
    });
    return view;
}

function press(options = {}) {
    return new MouseEvent("mousedown", { bubbles: true, cancelable: true, button: 0, detail: 1, ...options });
}

function selectedText(view) {
    const { from, to } = view.state.selection.main;
    return view.state.sliceDoc(from, to);
}

describe("pressedInSelection", () => {
    it("is true for a single plain click inside the selection", () => {
        const view = viewWithPositions("one two three");
        select(view, 4, 7);

        expect(pressedInSelection(view, press({ clientX: 5 }))).toBe(true);
    });

    it.each([
        ["no selection", null, {}],
        ["a click outside the selection", [4, 7], { clientX: 10 }],
        ["a right click", [4, 7], { clientX: 5, button: 2 }],
        ["a double click", [4, 7], { clientX: 5, detail: 2 }],
        ["Shift", [4, 7], { clientX: 5, shiftKey: true }],
        ["Ctrl", [4, 7], { clientX: 5, ctrlKey: true }],
        ["Alt", [4, 7], { clientX: 5, altKey: true }],
    ])("is false for %s", (_description, range, options) => {
        const view = viewWithPositions("one two three");
        if (range) {
            select(view, ...range);
        }

        expect(pressedInSelection(view, press({ clientX: 5, ...options }))).toBe(false);
    });

    it("is false where there is no text", () => {
        const view = viewWithPositions("one two three");
        select(view, 4, 7);
        view.posAtCoords.mockReturnValue(null);

        expect(pressedInSelection(view, press({ clientX: 5 }))).toBe(false);
    });

    it("counts the selection's edges only over the selected text", () => {
        const view = viewWithPositions("one two three");
        select(view, 4, 7);
        view.posAtCoords.mockImplementation(({ y }) => y);

        expect(pressedInSelection(view, press({ clientY: 4, clientX: 4.5 }))).toBe(true);
        expect(pressedInSelection(view, press({ clientY: 4, clientX: 3.5 }))).toBe(false);
        expect(pressedInSelection(view, press({ clientY: 7, clientX: 6.5 }))).toBe(true);
        expect(pressedInSelection(view, press({ clientY: 7, clientX: 7.5 }))).toBe(false);
    });

    it("treats an edge without coordinates as outside", () => {
        const view = viewWithPositions("one two three");
        select(view, 4, 7);
        view.posAtCoords.mockImplementation(({ y }) => y);
        view.coordsAtPos.mockReturnValue(null);

        expect(pressedInSelection(view, press({ clientY: 4, clientX: 4 }))).toBe(false);
        expect(pressedInSelection(view, press({ clientY: 7, clientX: 7 }))).toBe(false);
    });
});

describe("dropText", () => {
    it("moves the text and selects it at its new place", () => {
        const view = viewWithPositions("one two three");

        dropText(view, { from: 4, to: 8 }, 13, false);

        expect(view.state.doc.toString()).toBe("one threetwo ");
        expect(selectedText(view)).toBe("two ");
    });

    it("moves text backwards", () => {
        const view = viewWithPositions("one two three");

        dropText(view, { from: 8, to: 13 }, 0, false);

        expect(view.state.doc.toString()).toBe("threeone two ");
        expect(selectedText(view)).toBe("three");
    });

    it("copies instead of moving when asked", () => {
        const view = viewWithPositions("one two");

        dropText(view, { from: 0, to: 3 }, 7, true);

        expect(view.state.doc.toString()).toBe("one twoone");
    });

    it("does nothing when dropped onto the text itself", () => {
        const view = viewWithPositions("one two three");

        dropText(view, { from: 4, to: 7 }, 5, false);

        expect(view.state.doc.toString()).toBe("one two three");
    });

    it("is one undo step", () => {
        const view = viewWithPositions("one two three");

        dropText(view, { from: 4, to: 8 }, 13, false);
        undo(view);

        expect(view.state.doc.toString()).toBe("one two three");
    });
});

describe("trackDrag", () => {
    function startDrag(view, from, to, pressAt) {
        select(view, from, to);
        trackDrag(view, press({ clientX: pressAt }), settings);
    }

    it("moves the selection to where the button is released", () => {
        const view = viewWithPositions("one two three");
        startDrag(view, 4, 8, 5);

        mouse(document, "mousemove", { clientX: 12, buttons: 1 });
        expect(view.contentDOM.querySelector(".bd-drop-caret")).not.toBeNull();
        mouse(document, "mouseup", { clientX: 13 });

        expect(view.state.doc.toString()).toBe("one threetwo ");
        expect(view.contentDOM.querySelector(".bd-drop-caret")).toBeNull();
    });

    it("copies when Ctrl is held on release", () => {
        const view = viewWithPositions("one two");
        startDrag(view, 0, 3, 1);

        mouse(document, "mousemove", { clientX: 7, buttons: 1 });
        mouse(document, "mouseup", { clientX: 7, ctrlKey: true });

        expect(view.state.doc.toString()).toBe("one twoone");
    });

    it("places the cursor when the pointer didn't move past the threshold", () => {
        const view = viewWithPositions("one two three");
        startDrag(view, 4, 8, 5);

        mouse(document, "mousemove", { clientX: 6, buttons: 1 });
        mouse(document, "mouseup", { clientX: 6 });

        expect(view.state.doc.toString()).toBe("one two three");
        expect(view.state.selection.main).toMatchObject({ from: 6, to: 6 });
    });

    it("is cancelled by Esc", () => {
        const view = viewWithPositions("one two three");
        startDrag(view, 4, 8, 5);

        mouse(document, "mousemove", { clientX: 12, buttons: 1 });
        const escape = key(document, "Escape");
        mouse(document, "mouseup", { clientX: 13 });

        expect(escape.defaultPrevented).toBe(true);
        expect(view.state.doc.toString()).toBe("one two three");
        expect(view.contentDOM.querySelector(".bd-drop-caret")).toBeNull();
    });

    it("ignores other keys while dragging", () => {
        const view = viewWithPositions("one two three");
        startDrag(view, 4, 8, 5);

        mouse(document, "mousemove", { clientX: 12, buttons: 1 });
        expect(key(document, "a").defaultPrevented).toBe(false);
        mouse(document, "mouseup", { clientX: 13 });

        expect(view.state.doc.toString()).toBe("one threetwo ");
    });

    it("is cancelled when the button was released outside the window", () => {
        const view = viewWithPositions("one two three");
        startDrag(view, 4, 8, 5);

        mouse(document, "mousemove", { clientX: 12, buttons: 1 });
        mouse(document, "mousemove", { clientX: 13, buttons: 0 });
        mouse(document, "mouseup", { clientX: 13 });

        expect(view.state.doc.toString()).toBe("one two three");
    });

    it("reuses the drop caret as the pointer moves", () => {
        const view = viewWithPositions("one two three");
        startDrag(view, 4, 8, 5);

        mouse(document, "mousemove", { clientX: 11, buttons: 1 });
        const caret = view.contentDOM.querySelector(".bd-drop-caret");
        mouse(document, "mousemove", { clientX: 12, buttons: 1 });

        expect(view.contentDOM.querySelector(".bd-drop-caret")).toBe(caret);
        key(document, "Escape");
    });

    it("keeps the drop caret where text is edited around it", () => {
        const view = viewWithPositions("one two three");
        startDrag(view, 4, 8, 5);

        mouse(document, "mousemove", { clientX: 12, buttons: 1 });
        view.dispatch({ changes: { from: 0, insert: "x" } });

        expect(view.contentDOM.querySelector(".bd-drop-caret")).not.toBeNull();
        key(document, "Escape");
    });
});

describe("edge scrolling", () => {
    function scrollableView() {
        const view = viewWithPositions("one two three");
        vi.spyOn(view.scrollDOM, "getBoundingClientRect").mockReturnValue({ top: 0, bottom: 100 });
        let scrollTop = 50;
        Object.defineProperty(view.scrollDOM, "scrollTop", { get: () => scrollTop, set: value => { scrollTop = value; }, configurable: true });
        return view;
    }

    it("measures how far past the margin the pointer is", () => {
        const view = scrollableView();

        expect(edgeDepth(view, { clientY: 10 }, 24)).toBe(-14);
        expect(edgeDepth(view, { clientY: 50 }, 24)).toBe(0);
        expect(edgeDepth(view, { clientY: 120 }, 24)).toBe(44);
    });

    it("scrolls faster the further the pointer goes, and stops when the drag ends", () => {
        vi.useFakeTimers({ toFake: ["requestAnimationFrame", "cancelAnimationFrame"] });
        const view = scrollableView();
        select(view, 4, 8);
        trackDrag(view, press({ clientX: 5, clientY: 50 }), settings);

        mouse(document, "mousemove", { clientX: 12, clientY: 50, buttons: 1 });
        vi.advanceTimersToNextFrame();
        expect(view.scrollDOM.scrollTop).toBe(50);

        mouse(document, "mousemove", { clientX: 12, clientY: 96, buttons: 1 });
        vi.advanceTimersToNextFrame();
        expect(view.scrollDOM.scrollTop).toBe(55);

        mouse(document, "mousemove", { clientX: 12, clientY: 0, buttons: 1 });
        vi.advanceTimersToNextFrame();
        expect(view.scrollDOM.scrollTop).toBe(49);

        mouse(document, "mouseup", { clientX: 12, clientY: 0 });
        vi.advanceTimersToNextFrame();
        expect(view.scrollDOM.scrollTop).toBe(49);
    });
});

describe("dragMove extension", () => {
    it("takes over a press inside the selection", () => {
        const view = viewWithPositions("one two three");
        select(view, 4, 8);

        const event = press({ clientX: 5 });
        view.contentDOM.dispatchEvent(event);
        mouse(document, "mousemove", { clientX: 12, buttons: 1 });
        mouse(document, "mouseup", { clientX: 13 });

        expect(event.defaultPrevented).toBe(true);
        expect(view.state.doc.toString()).toBe("one threetwo ");
    });

    it("leaves a press outside the selection to CodeMirror", () => {
        const view = viewWithPositions("one two three");
        select(view, 4, 8);

        const event = press({ clientX: 11 });
        view.contentDOM.dispatchEvent(event);
        mouse(document, "mouseup", { clientX: 11 });

        expect(view.state.doc.toString()).toBe("one two three");
    });
});
