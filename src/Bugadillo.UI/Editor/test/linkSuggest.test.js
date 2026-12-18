import { describe, expect, it, vi } from "vitest";
import { CompletionContext, acceptCompletion, closeCompletion, completionStatus, currentCompletions, startCompletion } from "@codemirror/autocomplete";
import { EditorState } from "@codemirror/state";
import { markdown } from "@codemirror/lang-markdown";
import { linkContext, linkSource, linkSuggestions } from "../src/linkSuggest.js";
import { createView } from "./helpers.js";

const notes = [
    { title: "Meeting Notes", location: "Work\\meeting.md", link: "Work/meeting.md" },
    { title: "Plan [draft]", location: "plan.md", link: "plan.md" },
];

const headings = [
    { text: "Zebra", location: "Work\\meeting.md", link: "Work/meeting.md#zebra" },
    { text: "Agenda", location: "Work\\meeting.md", link: "Work/meeting.md#agenda" },
];

function fakeSuggest() {
    return {
        notes: vi.fn(async () => notes),
        headingsByName: vi.fn(async () => headings),
        headingsByLink: vi.fn(async () => headings),
    };
}

async function complete(doc, suggest = fakeSuggest(), position = doc.length) {
    const state = EditorState.create({ doc, extensions: [markdown()] });
    return linkSource(suggest)(new CompletionContext(state, position, false));
}

function applied(doc, result, index = 0) {
    const view = createView(doc);
    result.options[index].apply(view, result.options[index], result.from, doc.length);
    const text = view.state.doc.toString();
    const cursor = view.state.selection.main.head;
    view.destroy();
    return { text, cursor };
}

describe("linkContext", () => {
    it("finds link text after [ and a destination after ](", () => {
        expect(linkContext("See [Mee", "")).toEqual({ kind: "textNote", start: 4, query: "Mee" });
        expect(linkContext("[Meeting#ag", "")).toEqual({ kind: "textHeading", start: 0, name: "Meeting", query: "ag" });
        expect(linkContext("[x](Work/me", "")).toEqual({ kind: "destinationNote", start: 4, query: "Work/me" });
        expect(linkContext("[x](Work/m.md#ag", "")).toEqual({ kind: "destinationHeading", start: 4, link: "Work/m.md", query: "ag" });
    });

    it("leaves footnotes, images, escaped brackets, and closed link text alone", () => {
        expect(linkContext("[^1", "")).toBeNull();
        expect(linkContext("![alt", "")).toBeNull();
        expect(linkContext("\\[not", "")).toBeNull();
        expect(linkContext("[text", "](a.md)")).toBeNull();
        expect(linkContext("plain text", "")).toBeNull();
    });
});

describe("linkSource", () => {
    it("suggests notes by title and writes the whole link, escaping brackets in the title", async () => {
        const suggest = fakeSuggest();
        const result = await complete("See [pl", suggest);

        expect(suggest.notes).toHaveBeenCalled();
        expect(result.from).toBe(5);
        expect(result.options.map(option => [option.label, option.detail])).toEqual([["Meeting Notes", "Work\\meeting.md"], ["Plan [draft]", "plan.md"]]);
        expect(result.validFor.test("more words")).toBe(true);
        expect(result.validFor.test("a#")).toBe(false);
        expect(applied("See [pl", result, 1)).toEqual({ text: "See [Plan \\[draft\\]](plan.md)", cursor: 29 });
    });

    it("suggests a named note's headings in note order after #", async () => {
        const suggest = fakeSuggest();
        const result = await complete("[Meeting#", suggest);

        expect(suggest.headingsByName).toHaveBeenCalledWith("[Meeting#", "Meeting");
        expect(result.from).toBe(9);
        expect(result.options.map(option => option.boost)).toEqual([-0, -1]);
        expect(applied("[Meeting#", result, 1).text).toBe("[Agenda](Work/meeting.md#agenda)");
    });

    it("suggests only the link between ( and )", async () => {
        const suggest = fakeSuggest();
        const notesResult = await complete("[x](Wo", suggest);
        expect(notesResult.options.map(option => [option.label, option.detail])).toEqual([["Work/meeting.md", "Meeting Notes"], ["plan.md", "Plan [draft]"]]);
        expect(applied("[x](Wo", notesResult).text).toBe("[x](Work/meeting.md");

        const headingResult = await complete("[x](Work/meeting.md#a", suggest);
        expect(suggest.headingsByLink).toHaveBeenCalledWith("[x](Work/meeting.md#a", "Work/meeting.md");
        expect(headingResult.from).toBe(20);
        expect(applied("[x](Work/meeting.md#a", headingResult, 1).text).toBe("[x](Work/meeting.md#agenda");
    });

    it("offers nothing in code, outside links, or when C# has nothing", async () => {
        const suggest = fakeSuggest();

        expect(await complete("`[Mee` after", suggest, 5)).toBeNull();
        expect(await complete("```\n[Mee", suggest)).toBeNull();
        expect(await complete("plain", suggest)).toBeNull();
        expect(suggest.notes).not.toHaveBeenCalled();

        suggest.notes.mockResolvedValueOnce([]);
        expect(await complete("[a", suggest)).toBeNull();
    });
});

describe("linkSuggestions", () => {
    async function openList(doc) {
        const view = createView(doc, [markdown(), linkSuggestions(fakeSuggest())], { anchor: doc.length });
        startCompletion(view);
        await vi.waitFor(() => expect(completionStatus(view.state)).toBe("active"));
        // CodeMirror ignores accepting for a moment after the list opens (its interactionDelay), against stray keys.
        await new Promise(resolve => setTimeout(resolve, 100));
        return view;
    }

    it("accepts the chosen suggestion with Tab or Enter, and closes with Escape", async () => {
        const view = await openList("[Pl");
        expect(currentCompletions(view.state).map(option => option.label)).toEqual(["Plan [draft]"]);
        expect(acceptCompletion(view)).toBe(true);
        expect(view.state.doc.toString()).toBe("[Plan \\[draft\\]](plan.md)");
        view.destroy();

        const closing = await openList("[");
        expect(closeCompletion(closing)).toBe(true);
        expect(completionStatus(closing.state)).toBeNull();
        closing.destroy();
    });

    it("binds the keys only while the list is open", async () => {
        const view = await openList("[Pl");
        view.contentDOM.dispatchEvent(new KeyboardEvent("keydown", { key: "Tab", bubbles: true, cancelable: true }));
        expect(view.state.doc.toString()).toBe("[Plan \\[draft\\]](plan.md)");
        view.destroy();
    });
});
