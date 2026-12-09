import { describe, expect, it } from "vitest";
import { history } from "@codemirror/commands";
import { keymap } from "@codemirror/view";
import { SearchQuery, getSearchQuery, searchPanelOpen, setSearchQuery } from "@codemirror/search";
import { closeFind, findBarEditedDocument, findPanel, openFind, openReplace } from "../src/findPanel.js";
import { editorKeymap } from "../src/keymap.js";
import { editorCommands } from "../src/commands.js";
import { createView, fakeDotnet, key, select, settle, shortcuts } from "./helpers.js";

const labels = { findNext: "F3", findPrevious: "Shift+F3" };

function findView(doc, { limit = 1000, dotnet = fakeDotnet() } = {}) {
    return createView(doc, [history(), findPanel(labels, dotnet, limit), keymap.of(editorKeymap(shortcuts, editorCommands(dotnet)))]);
}

const field = (view, label) => view.dom.querySelector(`input[aria-label="${label}"]`);
const button = (view, label) => view.dom.querySelector(`button[aria-label="${label}"]`);
const status = view => view.dom.querySelector(".bd-find-status").textContent;
const query = view => getSearchQuery(view.state);
const isPressed = toggle => toggle.getAttribute("aria-pressed") === "true";
const docText = view => view.state.doc.toString();
const selected = view => {
    const { from, to } = view.state.selection.main;
    return { from, to };
};

function typeInto(input, value) {
    input.value = value;
    input.dispatchEvent(new Event("input", { bubbles: true }));
}

function search(view, text, { replace } = {}) {
    (replace === undefined ? openFind : openReplace)(view);
    typeInto(field(view, "Find"), text);
    if (replace !== undefined) {
        typeInto(field(view, "Replace"), replace);
    }
}

describe("opening the find bar", () => {
    it("opens it and focuses the find field", () => {
        const view = findView("one two");

        expect(openFind(view)).toBe(true);

        expect(searchPanelOpen(view.state)).toBe(true);
        expect(document.activeElement).toBe(field(view, "Find"));
        expect(field(view, "Replace").closest(".bd-find-row").hidden).toBe(true);
    });

    it("fills the find field with text the user selected", () => {
        const view = findView("one two");
        select(view, 4, 7);

        openFind(view);

        expect(field(view, "Find").value).toBe("two");
        expect(query(view).search).toBe("two");
    });

    it("keeps the query when the selection is a match find selected", () => {
        const view = findView("one two");
        search(view, "t.o");
        button(view, "Use regular expression").click();
        key(field(view, "Find"), "Enter");
        expect(selected(view)).toEqual({ from: 4, to: 7 });

        openFind(view);

        expect(query(view).search).toBe("t.o");
    });

    it("keeps the query for a selection over several lines", () => {
        const view = findView("one\ntwo");
        search(view, "one");
        select(view, 0, 7);

        openFind(view);

        expect(query(view).search).toBe("one");
    });

    it("escapes selected text for the query", () => {
        const view = findView("a.b c\\nd");
        openFind(view);
        button(view, "Use regular expression").click();
        select(view, 0, 3);
        openFind(view);
        expect(query(view).search).toBe("a\\.b");

        button(view, "Use regular expression").click();
        select(view, 4, 8);
        openFind(view);
        expect(query(view).search).toBe("c\\\\nd");
        expect(query(view).unquoted).toBe("c\\nd");
    });

    it("refocuses the find field when the bar is already open", () => {
        const view = findView("one two");
        openFind(view);
        button(view, "Use regular expression").focus();

        openFind(view);

        expect(document.activeElement).toBe(field(view, "Find"));
    });

    it("expands the replace row for replace, still focusing the find field", () => {
        const view = findView("one two");

        openReplace(view);

        expect(field(view, "Replace").closest(".bd-find-row").hidden).toBe(false);
        expect(document.activeElement).toBe(field(view, "Find"));
    });

    it("can be reopened from the bar with its shortcut", () => {
        const view = findView("one two");
        openFind(view);

        expect(key(field(view, "Find"), "f", { ctrlKey: true }).defaultPrevented).toBe(true);
        expect(key(field(view, "Find"), "h", { ctrlKey: true }).defaultPrevented).toBe(true);
        expect(field(view, "Replace").closest(".bd-find-row").hidden).toBe(false);
    });
});

describe("closing the find bar", () => {
    it("does nothing when the bar is closed", () => {
        expect(closeFind(findView("one"))).toBe(false);
    });

    it("closes with Esc", () => {
        const view = findView("one");
        openFind(view);

        key(field(view, "Find"), "Escape");

        expect(searchPanelOpen(view.state)).toBe(false);
    });

    it("turns off find in selection", () => {
        const view = findView("one two");
        search(view, "o");
        select(view, 0, 3);
        button(view, "Find in selection").click();

        closeFind(view);

        expect(query(view).test).toBeUndefined();
        expect(view.contentDOM.querySelector(".bd-search-area")).toBeNull();
        expect(findBarEditedDocument(view)).toBe(false);
    });
});

describe("match count", () => {
    it.each([
        ["", "a a a", ""],
        ["b", "a a a", "No matches"],
        ["a", "a a a", "3 matches"],
        ["a", "a b", "1 match"],
    ])("for %j in %j is %j", (text, doc, expected) => {
        const view = findView(doc);

        search(view, text);

        expect(status(view)).toBe(expected);
    });

    it("reports an invalid regular expression", () => {
        const view = findView("a a");
        search(view, "(");

        button(view, "Use regular expression").click();

        expect(status(view)).toBe("Invalid pattern");
    });

    it("shows which match is selected", () => {
        const view = findView("a a a");
        search(view, "a");

        key(field(view, "Find"), "Enter");
        key(field(view, "Find"), "Enter");

        expect(status(view)).toBe("2 of 3");
    });

    it("stops counting at the limit", () => {
        const view = findView("a a a", { limit: 2 });
        search(view, "a");
        expect(status(view)).toBe("2+ matches");

        key(field(view, "Find"), "Enter");
        expect(status(view)).toBe("1 of 2+");
    });

    it("shows an exact count that equals the limit", () => {
        const view = findView("a a", { limit: 2 });

        search(view, "a");

        expect(status(view)).toBe("2 matches");
    });

    it("updates when the note changes", () => {
        const view = findView("a");
        search(view, "a");

        view.dispatch({ changes: { from: 1, insert: " a" } });

        expect(status(view)).toBe("2 matches");
    });
});

describe("options", () => {
    it("match case", () => {
        const view = findView("A a");
        search(view, "a");

        button(view, "Match case").click();

        expect(isPressed(button(view, "Match case"))).toBe(true);
        expect(query(view).caseSensitive).toBe(true);
        expect(status(view)).toBe("1 match");
    });

    it("whole word, shown underlined", () => {
        const view = findView("an a");
        search(view, "a");

        button(view, "Match whole word").click();

        expect(button(view, "Match whole word").classList.contains("bd-find-whole-word")).toBe(true);
        expect(query(view).wholeWord).toBe(true);
        expect(status(view)).toBe("1 match");
    });

    it("follow a query set from elsewhere", () => {
        const view = findView("one");
        openReplace(view);

        view.dispatch({ effects: setSearchQuery.of(new SearchQuery({ search: "x", replace: "y", caseSensitive: true, regexp: true, wholeWord: true })) });

        expect(field(view, "Find").value).toBe("x");
        expect(field(view, "Replace").value).toBe("y");
        expect(["Match case", "Match whole word", "Use regular expression"].map(label => isPressed(button(view, label)))).toEqual([true, true, true]);
    });
});

describe("find in selection", () => {
    it("searches only the selected text, without changing the selection", () => {
        const view = findView("one two one");
        search(view, "one");
        select(view, 0, 7);

        button(view, "Find in selection").click();

        expect(status(view)).toBe("1 match");
        expect(selected(view)).toEqual({ from: 0, to: 7 });
        const areaText = [...view.contentDOM.querySelectorAll(".bd-search-area")].map(element => element.textContent).join("");
        expect(areaText).toBe("one two");
    });

    it("keeps its area when other text is selected", () => {
        const view = findView("one two one");
        search(view, "one");
        select(view, 0, 7);
        button(view, "Find in selection").click();

        select(view, 8, 11);

        expect(status(view)).toBe("1 match");
    });

    it("searches everything again when turned off, still without changing the selection", () => {
        const view = findView("one two one");
        search(view, "one");
        select(view, 0, 7);
        button(view, "Find in selection").click();

        button(view, "Find in selection").click();

        expect(status(view)).toBe("2 matches");
        expect(selected(view)).toEqual({ from: 0, to: 7 });
        expect(view.contentDOM.querySelector(".bd-search-area")).toBeNull();
    });
});

describe("moving between matches", () => {
    it("goes forward with Enter and back with Shift + Enter", () => {
        const view = findView("a b a b");
        search(view, "b");

        key(field(view, "Find"), "Enter");
        expect(selected(view)).toEqual({ from: 2, to: 3 });
        key(field(view, "Find"), "Enter");
        expect(selected(view)).toEqual({ from: 6, to: 7 });
        key(field(view, "Find"), "Enter", { shiftKey: true });
        expect(selected(view)).toEqual({ from: 2, to: 3 });
    });

    it("has buttons labeled with their shortcuts", () => {
        const view = findView("a b a b");
        search(view, "b");

        button(view, "Next match (F3)").click();
        button(view, "Next match (F3)").click();
        button(view, "Previous match (Shift+F3)").click();

        expect(selected(view)).toEqual({ from: 2, to: 3 });
    });

    it("works with F3 from inside the bar", () => {
        const view = findView("a b a b");
        search(view, "b");

        expect(key(field(view, "Find"), "F3").defaultPrevented).toBe(true);
        expect(selected(view)).toEqual({ from: 2, to: 3 });
    });

    it("leaves other keys to the field", () => {
        const view = findView("a b");
        search(view, "b");

        expect(key(field(view, "Find"), "x").defaultPrevented).toBe(false);
    });
});

describe("replacing", () => {
    it("replaces the current match with the Replace button, then undoes it from the bar", () => {
        const view = findView("one two one");
        search(view, "one", { replace: "1" });
        key(field(view, "Find"), "Enter");

        button(view, "Replace").click();
        expect(docText(view)).toBe("1 two one");
        expect(findBarEditedDocument(view)).toBe(true);

        expect(key(button(view, "Replace"), "z", { ctrlKey: true }).defaultPrevented).toBe(true);
        expect(docText(view)).toBe("one two one");
        expect(key(button(view, "Replace"), "y", { ctrlKey: true }).defaultPrevented).toBe(true);
        expect(docText(view)).toBe("1 two one");
    });

    it("leaves undo to the field after typing in it", () => {
        const view = findView("one two one");
        search(view, "one", { replace: "1" });
        button(view, "Replace all").click();

        typeInto(field(view, "Replace"), "11");

        expect(findBarEditedDocument(view)).toBe(false);
        expect(key(field(view, "Replace"), "z", { ctrlKey: true }).defaultPrevented).toBe(false);
        expect(docText(view)).toBe("1 two 1");
    });

    it("replaces with Enter in the replace field", () => {
        const view = findView("one two one");
        search(view, "one", { replace: "1" });
        key(field(view, "Find"), "Enter");

        key(field(view, "Replace"), "Enter");

        expect(docText(view)).toBe("1 two one");
    });

    it("preserves case through C# when the option is on", async () => {
        const dotnet = fakeDotnet({ PreserveCase: (matches, replacements) => replacements.map((text, idx) => matches[idx] === "ONE" ? text.toUpperCase() : text) });
        const view = findView("ONE one", { dotnet });
        search(view, "one", { replace: "uno" });

        button(view, "Preserve case").click();
        button(view, "Replace all").click();
        await settle();

        expect(isPressed(button(view, "Preserve case"))).toBe(true);
        expect(docText(view)).toBe("UNO uno");
    });
});

describe("layout and focus", () => {
    it("expands and collapses the replace row with its button", () => {
        const view = findView("one");
        openFind(view);
        const expand = button(view, "Show replace");

        expand.click();
        expect(expand.getAttribute("aria-expanded")).toBe("true");
        expect(expand.title).toBe("Hide replace");
        expect(field(view, "Replace").closest(".bd-find-row").hidden).toBe(false);

        expand.click();
        expect(expand.getAttribute("aria-expanded")).toBe("false");
    });

    it("puts the close button last, at the end of the bar", () => {
        const view = findView("one");
        openFind(view);

        expect(view.dom.querySelector(".bd-find").lastElementChild).toBe(button(view, "Close (Esc)"));
    });

    it("tabs from the find field straight to the replace field when it is showing", () => {
        const view = findView("one");
        openReplace(view);

        key(field(view, "Find"), "Tab");
        expect(document.activeElement).toBe(field(view, "Replace"));

        key(field(view, "Replace"), "Tab", { shiftKey: true });
        expect(document.activeElement).toBe(field(view, "Find"));
    });

    it("tabs from the find field to the options when the replace row is hidden", () => {
        const view = findView("one");
        openFind(view);

        key(field(view, "Find"), "Tab");

        expect(document.activeElement).toBe(button(view, "Match case"));
    });

    it("lets Tab leave the bar after the close button and before the expand button", () => {
        const view = findView("one");
        openReplace(view);

        expect(key(button(view, "Close (Esc)"), "Tab").defaultPrevented).toBe(false);
        expect(key(button(view, "Hide replace"), "Tab", { shiftKey: true }).defaultPrevented).toBe(false);
        expect(key(button(view, "Hide replace"), "Tab").defaultPrevented).toBe(true);
        expect(document.activeElement).toBe(field(view, "Find"));
    });

    it("leaves Ctrl + Tab and Alt + Tab alone", () => {
        const view = findView("one");
        openFind(view);

        expect(key(field(view, "Find"), "Tab", { ctrlKey: true }).defaultPrevented).toBe(false);
        expect(key(field(view, "Find"), "Tab", { altKey: true }).defaultPrevented).toBe(false);
    });

    it("ignores Tab from something outside its order", () => {
        const view = findView("one");
        openFind(view);

        expect(key(view.dom.querySelector(".bd-find-status"), "Tab").defaultPrevented).toBe(false);
    });

    it("closes with its close button", () => {
        const view = findView("one");
        openFind(view);

        button(view, "Close (Esc)").click();

        expect(searchPanelOpen(view.state)).toBe(false);
    });
});
