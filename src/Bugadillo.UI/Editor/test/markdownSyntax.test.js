import { describe, expect, it } from "vitest";
import { EditorState } from "@codemirror/state";
import { ensureSyntaxTree } from "@codemirror/language";
import { markdown } from "@codemirror/lang-markdown";
import { markdownExtensions } from "../src/markdownSyntax.js";

function nodeNames(text) {
    const state = EditorState.create({ doc: text, extensions: [markdown({ extensions: markdownExtensions })] });
    const names = [];
    ensureSyntaxTree(state, state.doc.length).iterate({ enter: node => { names.push(node.name); } });
    return names;
}

describe("highlight syntax", () => {
    it("parses ==text== as a highlight with its marks", () => {
        const names = nodeNames("Some ==marked== text");

        expect(names).toContain("Highlight");
        expect(names.filter(name => name === "HighlightMark")).toHaveLength(2);
    });

    it.each([
        ["three equals signs alone", "a === b"],
        ["a space after the opening marks", "Some == marked== text"],
        ["a space before the closing marks", "Some ==marked == text"],
        ["a single equals sign", "a = b"],
        ["marks at the end of the line", "Some =="],
    ])("does not highlight with %s", (_description, text) => {
        expect(nodeNames(text)).not.toContain("Highlight");
    });

    it("includes the other extra syntax", () => {
        const names = nodeNames("~~gone~~ H~2~O x^2^\n\n- [x] done");

        expect(names).toEqual(expect.arrayContaining(["Strikethrough", "Subscript", "Superscript", "Task"]));
    });
});
