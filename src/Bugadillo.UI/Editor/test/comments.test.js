import { describe, expect, it } from "vitest";
import { history, undo } from "@codemirror/commands";
import { toggleComment } from "../src/comments.js";
import { createView, fakeDotnet, select, settle } from "./helpers.js";

const commentB = {
    edit: { from: 2, to: 3, insert: "<!-- b -->" },
    selectionFrom: 7,
    selectionTo: 8,
};

describe("toggleComment", () => {
    it("sends the text and selection to C# and applies the result", async () => {
        const dotnet = fakeDotnet({ ToggleComment: () => commentB });
        const view = createView("a b c", [history()]);
        select(view, 2, 3);

        expect(toggleComment(dotnet)(view)).toBe(true);
        await settle();

        expect(dotnet.invokeMethodAsync).toHaveBeenCalledWith("ToggleComment", "a b c", 2, 3);
        expect(view.state.doc.toString()).toBe("a <!-- b --> c");
        expect(view.state.selection.main).toMatchObject({ from: 7, to: 8 });
    });

    it("is one undo step", async () => {
        const view = createView("a b c", [history()]);
        toggleComment(fakeDotnet({ ToggleComment: () => commentB }))(view);
        await settle();

        undo(view);

        expect(view.state.doc.toString()).toBe("a b c");
    });

    it("discards the result if the text changed while waiting", async () => {
        const view = createView("a b c");
        toggleComment(fakeDotnet({ ToggleComment: () => commentB }))(view);
        view.dispatch({ changes: { from: 0, insert: "x" } });
        await settle();

        expect(view.state.doc.toString()).toBe("xa b c");
    });

    it("does nothing when C# returns no result", async () => {
        const view = createView("a b c");
        toggleComment(fakeDotnet({ ToggleComment: () => null }))(view);
        await settle();

        expect(view.state.doc.toString()).toBe("a b c");
    });
});
