import { describe, expect, it, vi } from "vitest";
import { EditorState, Transaction } from "@codemirror/state";
import { EditorView } from "@codemirror/view";
import { ensureSyntaxTree } from "@codemirror/language";
import { markdown } from "@codemirror/lang-markdown";
import { history, undo } from "@codemirror/commands";
import { footnotes, isInLiteralText } from "../src/footnotes.js";
import { markdownExtensions } from "../src/markdownSyntax.js";
import { createView, fakeDotnet, key, select, settle } from "./helpers.js";

const cleanupDelay = 100;

function markdownState(doc) {
    const state = EditorState.create({ doc, extensions: [markdown({ extensions: markdownExtensions })] });
    ensureSyntaxTree(state, state.doc.length);
    return state;
}

function footnoteView(doc, dotnet) {
    return createView(doc, [markdown({ extensions: markdownExtensions }), history(), footnotes(dotnet, cleanupDelay)]);
}

// Runs the editor's input handlers as typing would, falling back to inserting the text like CodeMirror does.
function type(view, text) {
    const { from, to } = view.state.selection.main;
    const handled = view.state.facet(EditorView.inputHandler).some(handler => handler(view, from, to, text, () => null));
    if (!handled) {
        view.dispatch({ changes: { from, to, insert: text }, selection: { anchor: from + text.length }, userEvent: "input.type" });
    }
}

describe("isInLiteralText", () => {
    it.each([
        ["inline code", "a `x[` b", 4],
        ["a fenced code block", "```\nx[\n```", 6],
        ["an indented code block", "Para\n\n    x[", 12],
        ["a raw HTML block", "<div>\nx[\n</div>", 8],
        ["an HTML tag", "a <span title=\"x[\">b</span>", 18],
        ["an HTML comment", "a <!-- x[ --> b", 9],
    ])("is true in %s", (_description, doc, position) => {
        expect(isInLiteralText(markdownState(doc), position)).toBe(true);
    });

    it.each([
        ["plain text", "a x[ b", 4],
        ["a markdown HTML block", "<div markdown>\nx[\n</div>", 17],
        ["a markdown HTML block with other attributes", "<div class=\"aside\" markdown=\"1\">\nx[\n</div>", 35],
        ["text inside inline HTML", "a <span>x[</span>", 10],
    ])("is false in %s", (_description, doc, position) => {
        expect(isInLiteralText(markdownState(doc), position)).toBe(false);
    });

    it("keeps raw-content tags raw even with the attribute", () => {
        expect(isInLiteralText(markdownState("<pre markdown>\nx[\n</pre>"), 17)).toBe(true);
    });
});

describe("typing [^", () => {
    const insertion = {
        reference: { from: 4, to: 6, insert: "[^1]", cursor: 6 },
        definition: { from: 8, to: 8, insert: "\n\n[^1]: ", cursor: 16 },
    };

    it("asks C# to insert a footnote and applies both edits", async () => {
        const dotnet = fakeDotnet({ InsertFootnote: () => insertion });
        const view = footnoteView("Text", dotnet);
        select(view, 4);

        type(view, "[");
        type(view, "^");
        await settle();

        expect(dotnet.invokeMethodAsync).toHaveBeenCalledWith("InsertFootnote", "Text[^", 4, 6);
        expect(view.state.doc.toString()).toBe("Text[^1]\n\n[^1]: ");
        expect(view.state.selection.main.head).toBe(16);
    });

    it("can be undone back to the plain [^", async () => {
        const view = footnoteView("Text", fakeDotnet({ InsertFootnote: () => insertion }));
        select(view, 4);
        type(view, "[");
        type(view, "^");
        await settle();

        undo(view);
        undo(view);

        expect(view.state.doc.toString()).toBe("Text[^");
    });

    it("is plain text in code", async () => {
        const dotnet = fakeDotnet({ InsertFootnote: () => insertion });
        const view = footnoteView("`Text`", dotnet);
        ensureSyntaxTree(view.state, view.state.doc.length);
        select(view, 5);

        type(view, "[");
        type(view, "^");
        await settle();

        expect(dotnet.invokeMethodAsync).not.toHaveBeenCalled();
        expect(view.state.doc.toString()).toBe("`Text[^`");
    });

    it("ignores ^ that doesn't follow [", () => {
        const dotnet = fakeDotnet();
        const view = footnoteView("Text", dotnet);
        select(view, 4);

        type(view, "^");

        expect(dotnet.invokeMethodAsync).not.toHaveBeenCalled();
    });

    it("ignores ^ at the start of the note", () => {
        const dotnet = fakeDotnet();
        const view = footnoteView("Text", dotnet);
        select(view, 0);

        type(view, "^");

        expect(dotnet.invokeMethodAsync).not.toHaveBeenCalled();
    });

    it("discards the insertion if the text changed while waiting", async () => {
        const view = footnoteView("Text", fakeDotnet({ InsertFootnote: () => insertion }));
        select(view, 4);
        type(view, "[");
        type(view, "^");
        view.dispatch({ changes: { from: 0, insert: "x" } });
        await settle();

        expect(view.state.doc.toString()).toBe("xText[^");
    });
});

describe("Esc in a footnote definition", () => {
    it("returns to the reference", async () => {
        const dotnet = fakeDotnet({ FootnoteReferenceEnd: () => 8 });
        const view = footnoteView("See note[^1].\n\n[^1]: The note\n  continues.", dotnet);
        select(view, 40);

        const escape = key(view.contentDOM, "Escape");
        await settle();

        expect(escape.defaultPrevented).toBe(true);
        expect(dotnet.invokeMethodAsync).toHaveBeenCalledWith("FootnoteReferenceEnd", expect.any(String), 40);
        expect(view.state.selection.main.head).toBe(8);
    });

    it.each([
        ["outside a definition", "Text\n\n[^1]: note", 2],
        ["after a blank line ends the definition", "[^1]: note\n\nLater text", 15],
        ["on the first line when it is not a definition", "Text", 2],
    ])("does nothing %s", (_description, doc, position) => {
        const dotnet = fakeDotnet();
        const view = footnoteView(doc, dotnet);
        select(view, position);

        expect(key(view.contentDOM, "Escape").defaultPrevented).toBe(false);
        expect(dotnet.invokeMethodAsync).not.toHaveBeenCalled();
    });

    it("ignores other keys", () => {
        const view = footnoteView("[^1]: note", fakeDotnet());
        select(view, 5);

        expect(key(view.contentDOM, "a").defaultPrevented).toBe(false);
    });

    it("stays put when C# finds no reference or the text changed", async () => {
        const view = footnoteView("[^1]: note", fakeDotnet({ FootnoteReferenceEnd: () => null }));
        select(view, 5);

        key(view.contentDOM, "Escape");
        await settle();

        expect(view.state.selection.main.head).toBe(5);
    });
});

describe("clean-up after footnote changes", () => {
    function setUp(doc) {
        vi.useFakeTimers({ toFake: ["setTimeout", "clearTimeout"] });
        const dotnet = fakeDotnet({ CleanUpFootnotes: () => null });
        const view = footnoteView(doc, dotnet);
        return { view, dotnet, cleanUps: () => dotnet.invokeMethodAsync.mock.calls.filter(call => call[0] === "CleanUpFootnotes") };
    }

    it("runs once editing pauses after a footnote is removed, comparing with the text before", () => {
        const { view, cleanUps } = setUp("A[^1] B\n\n[^1]: a");

        view.dispatch({ changes: { from: 1, to: 5 }, userEvent: "delete" });
        view.dispatch({ changes: { from: 0, insert: "x" }, userEvent: "input.type" });
        expect(cleanUps()).toHaveLength(0);
        vi.advanceTimersByTime(cleanupDelay);

        expect(cleanUps()).toEqual([["CleanUpFootnotes", "xA B\n\n[^1]: a", "A[^1] B\n\n[^1]: a"]]);
    });

    it("leaves another tab's edits to that tab", () => {
        const { view, cleanUps } = setUp("A[^1] B\n\n[^1]: a");

        view.dispatch({ changes: { from: 1, to: 5 }, annotations: Transaction.remote.of(true) });
        vi.advanceTimersByTime(cleanupDelay);

        expect(cleanUps()).toHaveLength(0);
    });
    it("treats commenting a footnote out like removing it", () => {
        const { view, cleanUps } = setUp("A[^1] B\n\n[^1]: a");

        view.dispatch({ changes: [{ from: 1, insert: "<!--" }, { from: 5, insert: "-->" }], userEvent: "input.comment" });
        vi.advanceTimersByTime(cleanupDelay);

        expect(cleanUps()).toHaveLength(1);
    });

    it("ignores edits that don't change the footnotes", () => {
        const { view, cleanUps } = setUp("A[^1] B\n\n[^1]: a");

        view.dispatch({ changes: { from: 0, insert: "x" }, userEvent: "input.type" });
        vi.advanceTimersByTime(cleanupDelay);

        expect(cleanUps()).toHaveLength(0);
    });

    it("ignores its own edits and undo or redo", () => {
        const { view, cleanUps } = setUp("A[^1] B\n\n[^1]: a");

        view.dispatch({ changes: { from: 1, to: 5 }, userEvent: "input.footnote" });
        view.dispatch({ changes: { from: 0, to: 1 }, userEvent: "undo" });
        view.dispatch({ selection: { anchor: 0 } });
        vi.advanceTimersByTime(cleanupDelay);

        expect(cleanUps()).toHaveLength(0);
    });

    it("waits for the paste after a footnote is cut", () => {
        const { view, cleanUps } = setUp("A[^1] B\n\n[^1]: a");

        view.dispatch({ changes: { from: 1, to: 5 }, userEvent: "delete.cut" });
        vi.advanceTimersByTime(cleanupDelay);
        expect(cleanUps()).toHaveLength(0);

        view.dispatch({ changes: { from: 3, insert: "[^1]" }, userEvent: "input.paste" });
        vi.advanceTimersByTime(cleanupDelay);

        expect(cleanUps()).toEqual([["CleanUpFootnotes", "A B[^1]\n\n[^1]: a", "A[^1] B\n\n[^1]: a"]]);
    });

    it("applies the edit C# returns", async () => {
        vi.useFakeTimers({ toFake: ["setTimeout", "clearTimeout"] });
        const dotnet = fakeDotnet({ CleanUpFootnotes: () => ({ from: 3, to: 12, insert: "", cursor: null }) });
        const view = footnoteView("A B\n\n[^1]: a", dotnet);

        view.dispatch({ changes: { from: 0, insert: "[^1]" }, userEvent: "input.type" });
        view.dispatch({ changes: { from: 0, to: 4 }, userEvent: "delete" });
        vi.advanceTimersByTime(cleanupDelay);
        vi.useRealTimers();
        await settle();

        expect(view.state.doc.toString()).toBe("A B");
    });
});
