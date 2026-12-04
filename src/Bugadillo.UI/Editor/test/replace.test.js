import { describe, expect, it } from "vitest";
import { history, undo } from "@codemirror/commands";
import { Transaction } from "@codemirror/state";
import { EditorView } from "@codemirror/view";
import { SearchQuery, replaceAll, replaceNext, search, setSearchQuery } from "@codemirror/search";
import { runReplace } from "../src/replace.js";
import { createView, fakeDotnet, select, settle } from "./helpers.js";

function viewSearching(doc, query) {
    const view = createView(doc, [search(), history()]);
    view.dispatch({ effects: setSearchQuery.of(new SearchQuery(query)) });
    return view;
}

const upperCaseFirst = { PreserveCase: (matches, replacements) => replacements.map((text, idx) => idx === 0 ? text.toUpperCase() : text) };

describe("runReplace without preserve case", () => {
    it("runs the command directly", () => {
        const dotnet = fakeDotnet();
        const view = viewSearching("cat cat", { search: "cat", replace: "dog" });

        runReplace(view, replaceAll, dotnet, false);

        expect(view.state.doc.toString()).toBe("dog dog");
        expect(dotnet.invokeMethodAsync).not.toHaveBeenCalled();
    });
});

describe("runReplace with preserve case", () => {
    it("sends the matches and replacements to C# and applies the adjusted text", async () => {
        const dotnet = fakeDotnet(upperCaseFirst);
        const view = viewSearching("Cat cat", { search: "cat", replace: "dog" });

        runReplace(view, replaceAll, dotnet, true);
        await settle();

        expect(dotnet.invokeMethodAsync).toHaveBeenCalledWith("PreserveCase", ["Cat", "cat"], ["dog", "dog"]);
        expect(view.state.doc.toString()).toBe("DOG dog");
    });

    it("replaces the selected match and moves to the next one", async () => {
        const view = viewSearching("Cat cat", { search: "cat", replace: "dogs" });
        select(view, 0, 3);

        runReplace(view, replaceNext, fakeDotnet(upperCaseFirst), true);
        await settle();

        expect(view.state.doc.toString()).toBe("DOGS cat");
        expect(view.state.selection.main).toMatchObject({ from: 5, to: 8 });
    });

    it("is one undo step, labeled as a replace", async () => {
        const changeEvents = [];
        const recordChanges = EditorView.updateListener.of(update => {
            for (const transaction of update.transactions.filter(transaction => transaction.docChanged)) {
                changeEvents.push(transaction.annotation(Transaction.userEvent));
            }
        });
        const view = createView("Cat cat", [search(), history(), recordChanges]);
        view.dispatch({ effects: setSearchQuery.of(new SearchQuery({ search: "cat", replace: "dog" })) });

        runReplace(view, replaceAll, fakeDotnet(upperCaseFirst), true);
        await settle();
        undo(view);

        expect(changeEvents).toEqual(["input.replace.all", "undo"]);
        expect(view.state.doc.toString()).toBe("Cat cat");
    });

    it("applies a command that changes no text as it is", async () => {
        const dotnet = fakeDotnet(upperCaseFirst);
        const view = viewSearching("Cat cat", { search: "cat", replace: "dog" });
        select(view, 1);

        runReplace(view, replaceNext, dotnet, true);
        await settle();

        expect(view.state.doc.toString()).toBe("Cat cat");
        expect(view.state.selection.main).toMatchObject({ from: 4, to: 7 });
        expect(dotnet.invokeMethodAsync).not.toHaveBeenCalled();
    });

    it("does nothing when the command makes no transaction", async () => {
        const dotnet = fakeDotnet(upperCaseFirst);
        const view = viewSearching("Cat", { search: "cat", replace: "dog" });

        runReplace(view, () => false, dotnet, true);
        await settle();

        expect(view.state.doc.toString()).toBe("Cat");
        expect(dotnet.invokeMethodAsync).not.toHaveBeenCalled();
    });

    it("discards the result if the text changed while waiting", async () => {
        const view = viewSearching("Cat cat", { search: "cat", replace: "dog" });

        runReplace(view, replaceAll, fakeDotnet(upperCaseFirst), true);
        view.dispatch({ changes: { from: 0, insert: "x" } });
        await settle();

        expect(view.state.doc.toString()).toBe("xCat cat");
    });
});
