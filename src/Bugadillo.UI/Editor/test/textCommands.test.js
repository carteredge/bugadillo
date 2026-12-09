import { describe, expect, it } from "vitest";
import { Transaction } from "@codemirror/state";
import { EditorView } from "@codemirror/view";
import { history, undo } from "@codemirror/commands";
import { textCommand } from "../src/textCommands.js";
import { createView, fakeDotnet, select, settle } from "./helpers.js";

const commentB = {
    edit: { from: 2, to: 3, insert: "<!-- b -->" },
    selectionFrom: 7,
    selectionTo: 8,
};

describe("textCommand", () => {
    it("sends the text, selection, and extra arguments to C# and applies the result", async () => {
        const dotnet = fakeDotnet({ Sort: () => commentB });
        const view = createView("a b c", [history()]);
        select(view, 2, 3);

        expect(textCommand(dotnet, "Sort", "input.sort", true)(view)).toBe(true);
        await settle();

        expect(dotnet.invokeMethodAsync).toHaveBeenCalledWith("Sort", "a b c", 2, 3, true);
        expect(view.state.doc.toString()).toBe("a <!-- b --> c");
        expect(view.state.selection.main).toMatchObject({ from: 7, to: 8 });
    });

    it("labels the change and makes it one undo step", async () => {
        const events = [];
        const record = EditorView.updateListener.of(update => {
            update.transactions.filter(transaction => transaction.docChanged).forEach(transaction => events.push(transaction.annotation(Transaction.userEvent)));
        });
        const view = createView("a b c", [history(), record]);
        textCommand(fakeDotnet({ ToggleComment: () => commentB }), "ToggleComment", "input.comment")(view);
        await settle();

        undo(view);

        expect(events).toEqual(["input.comment", "undo"]);
        expect(view.state.doc.toString()).toBe("a b c");
    });

    it("discards the result if the text changed while waiting", async () => {
        const view = createView("a b c");
        textCommand(fakeDotnet({ ToggleComment: () => commentB }), "ToggleComment", "input.comment")(view);
        view.dispatch({ changes: { from: 0, insert: "x" } });
        await settle();

        expect(view.state.doc.toString()).toBe("xa b c");
    });

    it("does nothing when C# returns no result", async () => {
        const view = createView("a b c");
        textCommand(fakeDotnet({ ToggleComment: () => null }), "ToggleComment", "input.comment")(view);
        await settle();

        expect(view.state.doc.toString()).toBe("a b c");
    });
});
