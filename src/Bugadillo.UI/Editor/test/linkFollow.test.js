import { describe, expect, it, vi } from "vitest";
import { EditorState } from "@codemirror/state";
import { markdown } from "@codemirror/lang-markdown";
import { ensureSyntaxTree } from "@codemirror/language";
import { linkAt, linkFollowing, linkUnder } from "../src/linkFollow.js";
import { markdownExtensions } from "../src/markdownSyntax.js";
import { createView, key, mouse } from "./helpers.js";

function stateOf(doc) {
    const state = EditorState.create({ doc, extensions: [markdown({ extensions: markdownExtensions })] });
    ensureSyntaxTree(state, state.doc.length);
    return state;
}

function urlAt(doc, marker) {
    return linkAt(stateOf(doc), doc.indexOf(marker))?.url ?? null;
}

describe("linkAt", () => {
    it("finds inline links and images, anywhere in them", () => {
        expect(urlAt("See [the docs](docs/a.md#intro) now", "the")).toBe("docs/a.md#intro");
        expect(urlAt("See [the docs](docs/a.md#intro) now", "docs/")).toBe("docs/a.md#intro");
        expect(urlAt("![chart](images/chart.png)", "chart]")).toBe("images/chart.png");
        expect(urlAt("[a](<with space.md>)", "a]")).toBe("<with space.md>");
    });

    it("finds autolinks, adding mailto: to an email address", () => {
        expect(urlAt("<https://example.com>", "example")).toBe("https://example.com");
        expect(urlAt("<me@example.com>", "me@")).toBe("mailto:me@example.com");
        expect(urlAt("<mailto:me@example.com>", "me@")).toBe("mailto:me@example.com");
        expect(urlAt("[Write](mailto:me@example.com)", "Write")).toBe("mailto:me@example.com");
    });

    it("leaves bare addresses alone, since they aren't Markdown links", () => {
        expect(urlAt("Go to https://example.com today", "example")).toBeNull();
        expect(urlAt("Go to www.example.com today", "example")).toBeNull();
        expect(urlAt("Mail me@example.com today", "me@")).toBeNull();
    });

    it("follows reference links to their definitions", () => {
        const doc = "[full][Ref] and [Ref] and [ref][]\n\n[ref]: target.md\n";
        expect(urlAt(doc, "full")).toBe("target.md");
        expect(urlAt(doc, "Ref] and [ref")).toBe("target.md");
        expect(urlAt(doc, "ref][]")).toBe("target.md");
        expect(urlAt(doc, "target.md")).toBe("target.md");
        expect(urlAt("[missing][nowhere]", "missing")).toBeNull();
        expect(urlAt("[a]\n\n[a]: first.md\n\n[a]: second.md\n\n[b]: other.md\n", "a]")).toBe("first.md");
    });

    it("leaves footnotes and plain text alone", () => {
        const doc = "Text[^1] here.\n\n[^1]: The note.\n";
        expect(urlAt(doc, "^1]")).toBeNull();
        expect(urlAt(doc, "The note")).toBeNull();
        expect(urlAt(doc, "here")).toBeNull();
        expect(urlAt("[^2]: word\n", "word")).toBeNull();
    });
});

function linkView(doc, follow = vi.fn()) {
    const view = createView(doc, [markdown({ extensions: markdownExtensions }), linkFollowing(follow)]);
    ensureSyntaxTree(view.state, view.state.doc.length);
    view.coordsAtPos = () => ({ left: 0, right: 1000, top: 0, bottom: 10 });
    return { view, follow };
}

describe("linkUnder", () => {
    it("counts a link's end only when the pointer is over the link", () => {
        const { view } = linkView("[a](b.md)");
        view.posAtCoords = () => 9;
        expect(linkUnder(view, { clientX: 5, clientY: 0 })?.url).toBe("b.md");

        view.coordsAtPos = () => ({ left: 0, right: 10, top: 0, bottom: 10 });
        expect(linkUnder(view, { clientX: 50, clientY: 0 })).toBeNull();

        view.posAtCoords = () => null;
        expect(linkUnder(view, { clientX: 5, clientY: 0 })).toBeNull();
    });
});

describe("linkFollowing", () => {
    it("follows a link on Ctrl + click only", () => {
        const { view, follow } = linkView("Read [this](a.md).");
        view.posAtCoords = () => 7;

        mouse(view.contentDOM, "mousedown");
        mouse(view.contentDOM, "mousedown", { ctrlKey: true, shiftKey: true });
        mouse(view.contentDOM, "mousedown", { ctrlKey: true, button: 1 });
        expect(follow).not.toHaveBeenCalled();

        mouse(view.contentDOM, "mousedown", { ctrlKey: true });
        expect(follow).toHaveBeenCalledWith("a.md");

        view.posAtCoords = () => 1;
        mouse(view.contentDOM, "mousedown", { ctrlKey: true });
        expect(follow).toHaveBeenCalledTimes(1);
    });

    it("underlines the link under the pointer while Ctrl is held", () => {
        const { view } = linkView("Read [this](a.md).");
        view.posAtCoords = () => 7;
        const underlined = () => view.contentDOM.querySelectorAll(".bd-followable-link").length > 0;

        mouse(view.contentDOM, "mousemove");
        expect(underlined()).toBe(false);

        key(view.contentDOM, "Control", { ctrlKey: true });
        expect(underlined()).toBe(true);

        mouse(view.contentDOM, "mousemove", { ctrlKey: true });
        expect(underlined()).toBe(true);

        view.contentDOM.dispatchEvent(new KeyboardEvent("keyup", { key: "Shift", bubbles: true }));
        expect(underlined()).toBe(true);
        view.contentDOM.dispatchEvent(new KeyboardEvent("keyup", { key: "Control", bubbles: true }));
        expect(underlined()).toBe(false);

        mouse(view.contentDOM, "mousemove", { ctrlKey: true });
        view.dispatch({ changes: { from: 0, insert: "x" } });
        expect(underlined()).toBe(false);

        mouse(view.contentDOM, "mousemove", { ctrlKey: true });
        view.contentDOM.dispatchEvent(new MouseEvent("mouseleave"));
        expect(underlined()).toBe(false);

        key(view.contentDOM, "Control", { ctrlKey: true });
        key(view.contentDOM, "a", { ctrlKey: true });
        expect(underlined()).toBe(false);
    });
});
