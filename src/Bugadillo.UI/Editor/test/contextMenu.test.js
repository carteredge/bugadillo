import { describe, expect, it, vi } from "vitest";
import { contextMenu } from "../src/contextMenu.js";
import { createView, fakeDotnet, key, select } from "./helpers.js";

function setUp(doc = "first line\nsecond line") {
    const dotnet = fakeDotnet();
    const view = createView(doc, [contextMenu(dotnet)]);
    vi.spyOn(view, "coordsAtPos").mockReturnValue({ left: 40, right: 41, top: 20, bottom: 36 });
    vi.spyOn(view, "posAtCoords").mockReturnValue(null);
    return { view, dotnet, calls: () => dotnet.invokeMethodAsync.mock.calls };
}

function rightClick(target, { x = 10, y = 20, timeStamp } = {}) {
    const event = new MouseEvent("contextmenu", { bubbles: true, cancelable: true, button: 2, clientX: x, clientY: y });
    if (timeStamp !== undefined) {
        Object.defineProperty(event, "timeStamp", { value: timeStamp });
    }

    target.dispatchEvent(event);
    return event;
}

describe("right-click in the editor", () => {
    it("opens the editor's menu at the pointer instead of the browser's", () => {
        const { view, calls } = setUp();

        const event = rightClick(view.contentDOM, { x: 15, y: 25 });

        expect(event.defaultPrevented).toBe(true);
        expect(calls()).toEqual([["OpenContextMenu", 15, 25, false]]);
    });

    it("moves the cursor to the pointer when it is outside the selection", () => {
        const { view } = setUp();
        select(view, 0, 5);
        view.posAtCoords.mockReturnValue(14);

        rightClick(view.contentDOM);

        expect(view.state.selection.main.from).toBe(14);
        expect(view.state.selection.main.empty).toBe(true);
    });

    it("keeps the selection when the pointer is inside it", () => {
        const { view } = setUp();
        select(view, 0, 5);
        view.posAtCoords.mockReturnValue(3);

        rightClick(view.contentDOM);

        expect(view.state.selection.main.from).toBe(0);
        expect(view.state.selection.main.to).toBe(5);
    });

    it("keeps the selection when the pointer isn't over text", () => {
        const { view } = setUp();
        select(view, 2, 4);

        rightClick(view.contentDOM);

        expect(view.state.selection.main.from).toBe(2);
        expect(view.state.selection.main.to).toBe(4);
    });

    it("leaves the find panel's text boxes to the browser", () => {
        const { view, calls } = setUp();
        const panelInput = document.createElement("input");
        view.dom.append(panelInput);

        const event = rightClick(panelInput);
        const keyEvent = key(panelInput, "ContextMenu");

        expect(event.defaultPrevented).toBe(false);
        expect(keyEvent.defaultPrevented).toBe(false);
        expect(calls()).toEqual([]);
    });
});

describe("the keyboard", () => {
    it.each([
        ["the Menu key", "ContextMenu", {}],
        ["Shift + F10", "F10", { shiftKey: true }],
    ])("%s opens the menu at the cursor", (_, keyName, options) => {
        const { view, calls } = setUp();

        const event = key(view.contentDOM, keyName, options);

        expect(event.defaultPrevented).toBe(true);
        expect(calls()).toEqual([["OpenContextMenu", 40, 36, true]]);
    });

    it("opens at the top of the text when the cursor has no position on screen", () => {
        const { view, calls } = setUp();
        view.coordsAtPos.mockReturnValue(null);
        vi.spyOn(view.contentDOM, "getBoundingClientRect").mockReturnValue({ left: 5, bottom: 7 });

        key(view.contentDOM, "ContextMenu");

        expect(calls()).toEqual([["OpenContextMenu", 5, 7, true]]);
    });

    it("isn't opened twice by the browser's own event for the same key press", () => {
        const { view, calls } = setUp();

        const keyEvent = key(view.contentDOM, "ContextMenu");
        const followUp = rightClick(view.contentDOM, { timeStamp: keyEvent.timeStamp + 50 });

        expect(followUp.defaultPrevented).toBe(true);
        expect(calls()).toHaveLength(1);
    });

    it("doesn't stop a later right-click", () => {
        const { view, calls } = setUp();

        const keyEvent = key(view.contentDOM, "ContextMenu");
        rightClick(view.contentDOM, { timeStamp: keyEvent.timeStamp + 2000 });

        expect(calls()).toHaveLength(2);
    });

    it.each([
        ["F10", {}],
        ["F10", { shiftKey: true, ctrlKey: true }],
        ["a", { shiftKey: true }],
    ])("leaves %s %o alone", (keyName, options) => {
        const { view, calls } = setUp();

        expect(key(view.contentDOM, keyName, options).defaultPrevented).toBe(false);
        expect(calls()).toEqual([]);
    });
});

describe("destroy", () => {
    it("removes the listeners", () => {
        const { view, calls } = setUp();
        const content = view.contentDOM;
        const editor = view.dom;

        view.destroy();
        editor.append(content);
        rightClick(content);
        key(content, "ContextMenu");

        expect(calls()).toEqual([]);
    });
});
