import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { brokenLinks } from "../src/brokenLinks.js";
import { createView } from "./helpers.js";

function underlined(view) {
    return [...view.contentDOM.querySelectorAll(".bd-broken-link")].map(element => element.textContent);
}

// Answers like BrokenLinks: every link to gone.md is broken.
function checkGone(text) {
    return [...text.matchAll(/\[[^\]]*\]\(gone\.md\)/g)].map(match => ({ start: match.index, end: match.index + match[0].length }));
}

describe("brokenLinks", () => {
    beforeEach(() => vi.useFakeTimers());
    afterEach(() => vi.useRealTimers());

    it("underlines broken links at once, then a moment after typing stops", async () => {
        const check = vi.fn(async text => checkGone(text));
        const view = createView("[a](gone.md) [b](ok.md)", [brokenLinks(check, 1000).extension]);

        await vi.advanceTimersByTimeAsync(0);
        expect(underlined(view)).toEqual(["[a](gone.md)"]);

        view.dispatch({ changes: { from: view.state.doc.length, insert: " [c](gone.md)" } });
        await vi.advanceTimersByTimeAsync(999);
        expect(check).toHaveBeenCalledTimes(1);
        await vi.advanceTimersByTimeAsync(1);
        expect(underlined(view)).toEqual(["[a](gone.md)", "[c](gone.md)"]);
        view.destroy();
    });

    it("checks again when the editor gets focus, since other files may have changed", async () => {
        const check = vi.fn(async text => checkGone(text));
        const view = createView("[a](gone.md)", [brokenLinks(check, 1000).extension]);
        await vi.advanceTimersByTimeAsync(0);

        view.focus();
        view.dispatch({});
        await vi.advanceTimersByTimeAsync(0);

        expect(check).toHaveBeenCalledTimes(2);
        view.destroy();
    });
});
