import { describe, expect, it } from "vitest";
import { ChangeSet } from "@codemirror/state";
import { history, undo } from "@codemirror/commands";
import { sync } from "../src/sync.js";
import { createView, fakeAuthority, settle } from "./helpers.js";

// Two tabs on one note: each editor talks to the same fake central copy, as MarkdownEditor connects them to
// SharedText, and each is told to pull when the other's updates are accepted.
function twoTabs(text) {
    const authority = fakeAuthority();
    const editors = [];
    const hostFor = () => ({
        push: async (version, updates) => {
            const accepted = authority.PushUpdates(version, updates);
            if (accepted) {
                editors.forEach(editor => editor.pull());
            }

            return accepted;
        },
        pull: async version => authority.PullUpdates(version),
    });

    const make = id => {
        const synced = sync(hostFor(), 0, id);
        const view = createView(text, [history(), synced.extension]);
        editors.push(synced);
        return view;
    };

    return { left: make("left"), right: make("right"), authority };
}

async function settleAll() {
    for (let round = 0; round < 6; round++) {
        await settle();
    }
}

describe("sync", () => {
    it("keeps two tabs on one note showing the same text", async () => {
        const { left, right } = twoTabs("ab");

        left.dispatch({ changes: { from: 1, insert: "X" } });
        await settleAll();

        expect(right.state.doc.toString()).toBe("aXb");
        left.destroy();
        right.destroy();
    });

    it("fits an edit refused because another tab's came first after it", async () => {
        const { left, right, authority } = twoTabs("ab");

        left.dispatch({ changes: { from: 0, insert: "L" } });
        right.dispatch({ changes: { from: 2, insert: "R" } });
        await settleAll();

        expect(left.state.doc.toString()).toBe("LabR");
        expect(right.state.doc.toString()).toBe("LabR");
        expect(authority.updates.map(update => update.clientId)).toEqual(["left", "right"]);
        left.destroy();
        right.destroy();
    });

    it("undoes only this tab's own edits, keeping another tab's", async () => {
        const { left, right } = twoTabs("ab");

        right.dispatch({ changes: { from: 0, insert: "R" } });
        await settleAll();
        left.dispatch({ changes: { from: 3, insert: "L" } });
        await settleAll();
        undo(right);
        await settleAll();

        expect(right.state.doc.toString()).toBe("abL");
        expect(left.state.doc.toString()).toBe("abL");
        left.destroy();
        right.destroy();
    });
    it("stops once its editor is gone, and ignores empty or stale pulls", async () => {
        let answer;
        const pulls = [];
        const synced = sync({
            push: async () => new Promise(resolve => { answer = resolve; }),
            pull: async version => {
                pulls.push(version);
                return [];
            },
        }, 0, "tab");
        const view = createView("a", [synced.extension]);
        await settle();

        view.dispatch({ changes: { from: 0, insert: "x" } });
        view.dispatch({ changes: { from: 0, insert: "y" } });
        view.destroy();
        answer(true);
        await settleAll();
        await synced.pull();

        expect(pulls).toEqual([0]);
    });

    it("applies updates pulled from the central copy", async () => {
        const changes = ChangeSet.of([{ from: 0, insert: "host " }], 4).toJSON();
        const synced = sync({ push: async () => true, pull: async () => [{ clientId: "host", changes }] }, 0, "tab");
        const view = createView("note", [synced.extension]);

        await synced.pull();

        expect(view.state.doc.toString()).toBe("host note");
        view.destroy();
    });
});
