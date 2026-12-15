import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { spellcheck } from "../src/spellcheck.js";
import { createView } from "./helpers.js";

function underlined(view) {
    return [...view.contentDOM.querySelectorAll(".bd-misspelled")].map(element => element.textContent);
}

// Answers like SpellChecker: every "teh" is misspelled.
function checkTeh(text) {
    return [...text.matchAll(/teh/g)].map(match => ({ start: match.index, end: match.index + 3 }));
}

describe("spellcheck", () => {
    beforeEach(() => vi.useFakeTimers());
    afterEach(() => vi.useRealTimers());

    it("checks the note at once, then a moment after typing stops", async () => {
        const check = vi.fn(async text => checkTeh(text));
        const spelling = spellcheck(check, 500);
        const view = createView("teh cat", [spelling.extension]);

        await vi.advanceTimersByTimeAsync(0);
        expect(underlined(view)).toEqual(["teh"]);

        view.dispatch({ changes: { from: 7, insert: " teh" } });
        await vi.advanceTimersByTimeAsync(499);
        expect(check).toHaveBeenCalledTimes(1);
        expect(underlined(view)).toEqual(["teh"]);

        await vi.advanceTimersByTimeAsync(1);
        expect(check).toHaveBeenCalledTimes(2);
        expect(underlined(view)).toEqual(["teh", "teh"]);
        view.destroy();
    });

    it("moves underlines with edits, and drops answers for text that has changed since", async () => {
        let answer;
        const spelling = spellcheck(() => new Promise(resolve => { answer = resolve; }), 500);
        const view = createView("teh", [spelling.extension]);
        await vi.advanceTimersByTimeAsync(0);
        answer([{ start: 0, end: 3 }]);
        await vi.advanceTimersByTimeAsync(0);

        spelling.recheck();
        view.dispatch({ changes: { from: 0, insert: "A " } });
        expect(underlined(view)).toEqual(["teh"]);
        answer([]);
        await vi.advanceTimersByTimeAsync(0);

        expect(underlined(view)).toEqual(["teh"]);
        view.destroy();
    });

    it("rechecks on request, and stops once the editor is gone", async () => {
        const check = vi.fn(async text => checkTeh(text));
        const spelling = spellcheck(check, 500);
        const view = createView("teh", [spelling.extension]);
        await vi.advanceTimersByTimeAsync(0);

        await spelling.recheck();
        expect(check).toHaveBeenCalledTimes(2);

        view.destroy();
        await spelling.recheck();
        await vi.advanceTimersByTimeAsync(1000);
        expect(check).toHaveBeenCalledTimes(2);
    });

    it("keeps rechecking the newest editor when an older one goes away", async () => {
        const check = vi.fn(async text => checkTeh(text));
        const spelling = spellcheck(check, 500);
        const older = createView("old", [spelling.extension]);
        const newer = createView("new", [spelling.extension]);
        await vi.advanceTimersByTimeAsync(0);

        older.destroy();
        await spelling.recheck();

        expect(check).toHaveBeenLastCalledWith("new");
        newer.destroy();
    });

    it("ignores an answer that arrives after the editor is gone, or no answer at all", async () => {
        let answer;
        const spelling = spellcheck(() => new Promise(resolve => { answer = resolve; }), 500);
        const view = createView("teh", [spelling.extension]);
        await vi.advanceTimersByTimeAsync(0);

        answer(null);
        await vi.advanceTimersByTimeAsync(0);
        expect(underlined(view)).toEqual([]);

        spelling.recheck();
        view.destroy();
        answer([{ start: 0, end: 3 }]);
        await vi.advanceTimersByTimeAsync(0);
        expect(underlined(view)).toEqual([]);
    });
});
