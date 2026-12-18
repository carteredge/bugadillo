import { describe, expect, it, vi } from "vitest";
import { EditorView } from "@codemirror/view";
import { ensureSyntaxTree } from "@codemirror/language";
import { createEditor } from "../src/editor.js";
import { fakeDotnet, settle, shortcuts } from "./helpers.js";

const options = { footnoteCleanupDelay: 100, shortcuts, findMatchCountLimit: 1000, dragThreshold: 4, dragScrollMargin: 24 };

function mount(text, extraOptions = {}) {
    const parent = document.createElement("div");
    document.body.append(parent);
    return { parent, editor: createEditor(parent, text, fakeDotnet(), { ...options, ...extraOptions }) };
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

    it("runs commands by name after taking focus back", () => {
        const { editor } = mount("b\na");
        const focus = vi.spyOn(EditorView.prototype, "focus");

        expect(editor.runCommand("selectAll", null)).toBe(true);
        expect(editor.runCommand("toggleWordWrap")).toBe(true);

        expect(focus).toHaveBeenCalled();
        expect(editor.snapshot()).toMatchObject({ selectionFrom: 0, selectionTo: 3, wordWrap: false });
    });

    it("reports an unknown command", () => {
        const { editor } = mount("text");
        const error = vi.spyOn(console, "error").mockImplementation(() => {});

        expect(editor.runCommand("nothing")).toBe(false);
        expect(error).toHaveBeenCalledWith(expect.stringContaining("nothing"));
    });

    it("starts without word wrap when asked", () => {
        const parent = document.createElement("div");
        document.body.append(parent);

        const editor = createEditor(parent, "text", fakeDotnet(), { ...options, wordWrap: false });

        expect(editor.snapshot().wordWrap).toBe(false);
    });

    it("syncs its edits with the note's central copy, and pulls others' on request", async () => {
        const dotnet = fakeDotnet();
        const parent = document.createElement("div");
        document.body.append(parent);
        const editor = createEditor(parent, "a", dotnet, { ...options, clientId: "tab", version: 0 });

        editor.insertAtDrop("x");
        await settle();
        await settle();
        expect(dotnet.invokeMethodAsync).toHaveBeenCalledWith("PushUpdates", 0, [expect.objectContaining({ clientId: "tab" })]);

        await editor.pullUpdates();
        expect(dotnet.invokeMethodAsync).toHaveBeenCalledWith("PullUpdates", 1);
        expect(editor.getText()).toBe("xa");
        editor.destroy();
    });
    it("reveals a position for a link to a heading, within the text", () => {
        const { editor } = mount("# One\n\n## Two\n");

        editor.reveal(7);
        expect(editor.snapshot().selectionFrom).toBe(7);

        editor.reveal(500);
        expect(editor.snapshot().selectionFrom).toBe(14);
        editor.destroy();
    });

    it("passes Ctrl + clicked links to .NET", () => {
        const dotnet = fakeDotnet();
        const parent = document.createElement("div");
        document.body.append(parent);
        const editor = createEditor(parent, "[a](b.md)", dotnet, options);
        const view = EditorView.findFromDOM(parent.querySelector(".cm-editor"));
        ensureSyntaxTree(view.state, view.state.doc.length);
        view.posAtCoords = () => 1;

        view.contentDOM.dispatchEvent(new MouseEvent("mousedown", { bubbles: true, cancelable: true, ctrlKey: true }));

        expect(dotnet.invokeMethodAsync).toHaveBeenCalledWith("FollowLink", "b.md");
        editor.destroy();
    });

    it("edits a plain text file without Markdown, link following, or spellcheck", async () => {
        const dotnet = fakeDotnet({ CheckSpelling: () => [] });
        const parent = document.createElement("div");
        document.body.append(parent);
        const editor = createEditor(parent, "# [a](b.md) teh", dotnet, { ...options, plain: true });
        const view = EditorView.findFromDOM(parent.querySelector(".cm-editor"));
        view.posAtCoords = () => 5;

        view.contentDOM.dispatchEvent(new MouseEvent("mousedown", { bubbles: true, cancelable: true, ctrlKey: true }));
        await editor.recheckSpelling();

        expect(parent.querySelector(".cm-content").getAttribute("aria-label")).toBe("Text");
        expect(ensureSyntaxTree(view.state, view.state.doc.length)?.length ?? 0).toBe(0);
        expect(dotnet.invokeMethodAsync).not.toHaveBeenCalledWith("FollowLink", expect.anything());
        expect(dotnet.invokeMethodAsync).not.toHaveBeenCalledWith("CheckSpelling", expect.anything());
        await new Promise(resolve => setTimeout(resolve, 0));
        expect(dotnet.invokeMethodAsync).not.toHaveBeenCalledWith("FindBrokenLinks", expect.anything());
        view.dispatch({ changes: { from: view.state.doc.length, insert: " [" }, selection: { anchor: view.state.doc.length + 2 }, userEvent: "input.type" });
        await new Promise(resolve => setTimeout(resolve, 50));
        expect(dotnet.invokeMethodAsync).not.toHaveBeenCalledWith("SuggestNotes");
        editor.destroy();
    });

    it("checks a note's links and suggests links while one is typed", async () => {
        const dotnet = fakeDotnet({
            FindBrokenLinks: () => [{ start: 0, end: 9 }],
            SuggestNotes: () => [{ title: "B", location: "b.md", link: "b.md" }],
            SuggestHeadingsByName: () => [],
            SuggestHeadingsByLink: () => [],
        });
        const parent = document.createElement("div");
        document.body.append(parent);
        const editor = createEditor(parent, "[a](x.md)", dotnet, { ...options, brokenLinkDelay: 0 });
        const view = EditorView.findFromDOM(parent.querySelector(".cm-editor"));

        await vi.waitFor(() => expect(parent.querySelector(".bd-broken-link")?.textContent).toBe("[a](x.md)"));
        view.dispatch({ changes: { from: 9, insert: " [" }, selection: { anchor: 11 }, userEvent: "input.type" });
        await vi.waitFor(() => expect(dotnet.invokeMethodAsync).toHaveBeenCalledWith("SuggestNotes"));
        view.dispatch({ changes: { from: 11, insert: "#" }, selection: { anchor: 12 }, userEvent: "input.type" });
        await vi.waitFor(() => expect(dotnet.invokeMethodAsync).toHaveBeenCalledWith("SuggestHeadingsByName", "[a](x.md) [#", ""));
        view.dispatch({ changes: { from: 12, insert: "](b.md#" }, selection: { anchor: 19 }, userEvent: "input.type" });
        await vi.waitFor(() => expect(dotnet.invokeMethodAsync).toHaveBeenCalledWith("SuggestHeadingsByLink", "[a](x.md) [#](b.md#", "b.md"));
        editor.destroy();
    });

    it("asks .NET which words are misspelled, and applies edits only to the text they were made from", async () => {
        const dotnet = fakeDotnet({ CheckSpelling: () => [] });
        const parent = document.createElement("div");
        document.body.append(parent);
        const editor = createEditor(parent, "teh", dotnet, options);

        await editor.recheckSpelling();
        expect(dotnet.invokeMethodAsync).toHaveBeenCalledWith("CheckSpelling", "teh");

        expect(editor.applyEdit({ from: 0, to: 3, insert: "the" }, "other")).toBe(false);
        expect(editor.applyEdit({ from: 0, to: 3, insert: "the" }, "teh")).toBe(true);
        expect(editor.getText()).toBe("the");
        expect(editor.snapshot().selectionFrom).toBe(0);

        expect(editor.applyEdit({ from: 0, to: 3, insert: "these", cursor: 5 }, "the")).toBe(true);
        expect(editor.snapshot().selectionFrom).toBe(5);
        editor.destroy();
    });

    it("asks .NET for the link to a dropped web address", () => {
        const dotnet = fakeDotnet();
        const parent = document.createElement("div");
        document.body.append(parent);
        const editor = createEditor(parent, "", dotnet, options);
        const view = EditorView.findFromDOM(parent.querySelector(".cm-editor"));
        view.posAtCoords = () => 0;
        const drop = new Event("drop", { bubbles: true, cancelable: true });
        const data = { "text/uri-list": "https://example.com/" };
        drop.dataTransfer = { files: [{ name: "Example.url" }], types: ["Files"], getData: format => data[format] ?? "" };

        view.contentDOM.dispatchEvent(drop);

        expect(dotnet.invokeMethodAsync).toHaveBeenCalledWith("WebAddressDropped", "https://example.com/", "Example.url", null);
        editor.destroy();
    });

    it("reports its state for menus", () => {
        const { editor } = mount("text");

        expect(editor.snapshot()).toEqual({ text: "text", selectionFrom: 0, selectionTo: 0, undoDepth: 0, redoDepth: 0, wordWrap: true });
        editor.runCommand("selectAll");
        editor.runCommand("cut");
        expect(editor.snapshot()).toMatchObject({ text: "", undoDepth: 1 });
    });

    it("reports its placement, and starts at a placement it's given, kept within the text", () => {
        const scroll = vi.spyOn(EditorView, "scrollIntoView");
        const { parent, editor } = mount("one\ntwo\nthree", { placement: { anchor: 4, head: 99, top: 8 } });
        const scroller = parent.querySelector(".cm-scroller");
        Object.defineProperty(scroller, "clientHeight", { configurable: true, value: 200 });
        editor.remeasure();

        expect(editor.placement()).toEqual({ anchor: 4, head: 13, top: 0 });
        expect(scroll).toHaveBeenCalledWith(8, { y: "start" });
        scroll.mockClear();

        mount("text").editor.placement();
        expect(scroll).not.toHaveBeenCalled();
        scroll.mockRestore();
    });

    it("keeps a placement given while hidden until it's shown, and reports the top it last showed while hidden", () => {
        const scroll = vi.spyOn(EditorView, "scrollIntoView");
        const { parent, editor } = mount("one\ntwo\nthree", { placement: { anchor: 0, head: 0, top: 99 } });
        const scroller = parent.querySelector(".cm-scroller");

        editor.remeasure();
        expect(scroll).not.toHaveBeenCalled();
        expect(editor.placement().top).toBe(13);

        Object.defineProperty(scroller, "clientHeight", { configurable: true, value: 200 });
        editor.remeasure();
        expect(scroll).toHaveBeenCalledWith(13, { y: "start" });

        vi.spyOn(EditorView.prototype, "lineBlockAtHeight").mockReturnValue({ from: 4 });
        scroller.dispatchEvent(new Event("scroll"));
        Object.defineProperty(scroller, "clientHeight", { configurable: true, value: 0 });
        scroller.dispatchEvent(new Event("scroll"));
        expect(editor.placement().top).toBe(4);
        scroll.mockRestore();
    });
});
