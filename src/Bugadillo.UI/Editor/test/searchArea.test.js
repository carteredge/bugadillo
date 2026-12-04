import { describe, expect, it } from "vitest";
import { EditorSelection, EditorState } from "@codemirror/state";
import { areaFromSelection, isInSearchArea, searchArea, setSearchArea } from "../src/searchArea.js";
import { createView } from "./helpers.js";

function stateWith(doc, selection) {
    return EditorState.create({ doc, selection, extensions: [searchArea, EditorState.allowMultipleSelections.of(true)] });
}

describe("areaFromSelection", () => {
    it("uses every non-empty selected range", () => {
        const state = stateWith("one two three", EditorSelection.create([EditorSelection.range(0, 3), EditorSelection.cursor(5), EditorSelection.range(8, 13)]));

        expect(areaFromSelection(state)).toEqual([{ from: 0, to: 3 }, { from: 8, to: 13 }]);
    });

    it("uses the cursor's line when nothing is selected", () => {
        const state = stateWith("first\nsecond\nthird", EditorSelection.single(8));

        expect(areaFromSelection(state)).toEqual([{ from: 6, to: 12 }]);
    });
});

describe("searchArea", () => {
    it("starts empty and is set by its effect", () => {
        const state = stateWith("text");
        expect(state.field(searchArea)).toBeNull();

        const updated = state.update({ effects: setSearchArea.of([{ from: 1, to: 3 }]) }).state;
        expect(updated.field(searchArea)).toEqual([{ from: 1, to: 3 }]);
    });

    it("moves with edits and grows with text typed at its edges", () => {
        let state = stateWith("abcdef").update({ effects: setSearchArea.of([{ from: 2, to: 4 }]) }).state;

        state = state.update({ changes: { from: 0, insert: "xx" } }).state;
        expect(state.field(searchArea)).toEqual([{ from: 4, to: 6 }]);

        state = state.update({ changes: [{ from: 4, insert: "<" }, { from: 6, insert: ">" }] }).state;
        expect(state.field(searchArea)).toEqual([{ from: 4, to: 8 }]);
    });

    it("stays empty through edits when there is no area", () => {
        const state = stateWith("text").update({ changes: { from: 0, insert: "more " } }).state;

        expect(state.field(searchArea)).toBeNull();
    });

    it("highlights each non-empty range", () => {
        const view = createView("one two three", [searchArea]);

        view.dispatch({ effects: setSearchArea.of([{ from: 0, to: 3 }, { from: 5, to: 5 }]) });

        expect([...view.contentDOM.querySelectorAll(".bd-search-area")].map(element => element.textContent)).toEqual(["one"]);
        view.destroy();
    });
});

describe("isInSearchArea", () => {
    it("accepts every match when there is no area", () => {
        expect(isInSearchArea("x", stateWith("text"), 0, 1)).toBe(true);
        expect(isInSearchArea("x", EditorState.create({ doc: "text" }), 0, 1)).toBe(true);
    });

    it("accepts only matches entirely inside the area", () => {
        const state = stateWith("one two three").update({ effects: setSearchArea.of([{ from: 4, to: 7 }]) }).state;

        expect(isInSearchArea("two", state, 4, 7)).toBe(true);
        expect(isInSearchArea("one", state, 0, 3)).toBe(false);
        expect(isInSearchArea(" two", state, 3, 7)).toBe(false);
    });
});
