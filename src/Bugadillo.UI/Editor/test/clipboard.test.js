import { describe, expect, it } from "vitest";
import { Transaction } from "@codemirror/state";
import { EditorView } from "@codemirror/view";
import { copyToClipboard, cutToClipboard, pasteFromClipboard } from "../src/clipboard.js";
import { createView, fakeDotnet, select, settle } from "./helpers.js";

describe("copy", () => {
    it("puts the selected text on the clipboard", () => {
        const dotnet = fakeDotnet();
        const view = createView("one two");
        select(view, 4, 7);

        expect(copyToClipboard(dotnet)(view)).toBe(true);

        expect(dotnet.invokeMethodAsync).toHaveBeenCalledWith("SetClipboardText", "two");
        expect(view.state.doc.toString()).toBe("one two");
    });

    it("copies the whole line with its break when nothing is selected", () => {
        const dotnet = fakeDotnet();
        const view = createView("one\ntwo");
        select(view, 1);

        copyToClipboard(dotnet)(view);

        expect(dotnet.invokeMethodAsync).toHaveBeenCalledWith("SetClipboardText", "one\n");
    });
});

describe("cut", () => {
    it("copies and removes the selected text as a cut", () => {
        const events = [];
        const record = EditorView.updateListener.of(update => update.transactions.forEach(transaction => events.push(transaction.annotation(Transaction.userEvent))));
        const dotnet = fakeDotnet();
        const view = createView("one two", [record]);
        select(view, 3, 7);

        cutToClipboard(dotnet)(view);

        expect(dotnet.invokeMethodAsync).toHaveBeenCalledWith("SetClipboardText", " two");
        expect(view.state.doc.toString()).toBe("one");
        expect(events).toContain("delete.cut");
    });

    it("cuts the whole line when nothing is selected", () => {
        const view = createView("one\ntwo");
        select(view, 5);

        cutToClipboard(fakeDotnet())(view);

        expect(view.state.doc.toString()).toBe("one\n");
    });
});

describe("paste", () => {
    it("replaces the selection with the clipboard text as a paste", async () => {
        const events = [];
        const record = EditorView.updateListener.of(update => update.transactions.forEach(transaction => events.push(transaction.annotation(Transaction.userEvent))));
        const view = createView("one two", [record]);
        select(view, 4, 7);

        expect(pasteFromClipboard(fakeDotnet({ GetClipboardText: () => "three" }))(view)).toBe(true);
        await settle();

        expect(view.state.doc.toString()).toBe("one three");
        expect(view.state.selection.main.head).toBe(9);
        expect(events).toContain("input.paste");
    });

    it("does nothing when the clipboard has no text", async () => {
        const view = createView("one");

        pasteFromClipboard(fakeDotnet({ GetClipboardText: () => null }))(view);
        await settle();

        expect(view.state.doc.toString()).toBe("one");
    });
});
