import { describe, expect, it } from "vitest";
import { isWordWrapping, toggleWordWrap, wordWrap } from "../src/wordWrap.js";
import { createView } from "./helpers.js";

describe("word wrap", () => {
    it("is on by default and toggles", () => {
        const view = createView("text", [wordWrap()]);
        expect(isWordWrapping(view.state)).toBe(true);
        expect(view.contentDOM.classList.contains("cm-lineWrapping")).toBe(true);

        expect(toggleWordWrap(view)).toBe(true);
        expect(isWordWrapping(view.state)).toBe(false);
        expect(view.contentDOM.classList.contains("cm-lineWrapping")).toBe(false);

        toggleWordWrap(view);
        expect(isWordWrapping(view.state)).toBe(true);
    });
});
