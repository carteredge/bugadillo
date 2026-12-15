import { collab, getSyncedVersion, receiveUpdates, sendableUpdates } from "@codemirror/collab";
import { ChangeSet } from "@codemirror/state";
import { ViewPlugin } from "@codemirror/view";

// Keeps this editor's text in step with the note's central copy in C# (SharedText), so every tab showing the
// note shows the same text. It's @codemirror/collab's protocol: this editor's edits are pushed one push at a
// time, with the version they were made on. If another tab's edits came first, the push is refused; this editor
// then pulls them, collab fits its own edits after them, and the push is tried again. C# asks every editor to
// pull when new updates arrive, which is also how a push gets confirmed. Updates from elsewhere are marked
// remote, so they aren't in this tab's undo history and features that react to typing can ignore them.
export function sync(host, startVersion, clientID) {
    let current = null;

    const plugin = ViewPlugin.fromClass(class {
        constructor(view) {
            this.view = view;
            this.pushing = false;
            this.destroyed = false;
            current = this;
            // Updates may have arrived while the editor was being created.
            setTimeout(() => this.pull(), 0);
        }

        update(update) {
            if (update.docChanged) {
                this.push();
            }
        }

        async push() {
            const updates = sendableUpdates(this.view.state);
            if (this.pushing || updates.length === 0) {
                return;
            }

            this.pushing = true;
            const version = getSyncedVersion(this.view.state);
            await host.push(version, updates.map(update => ({ clientId: update.clientID, changes: update.changes.toJSON() })));
            this.pushing = false;
            if (this.destroyed) {
                return;
            }

            // Pulling confirms this editor's accepted edits, or brings in the ones that came first if they were
            // refused.
            await this.pull();

            // Edits made while waiting, or refused ones now fitted after the others, are pushed next.
            if (!this.destroyed && sendableUpdates(this.view.state).length > 0) {
                setTimeout(() => this.push(), 0);
            }
        }

        async pull() {
            const version = getSyncedVersion(this.view.state);
            const updates = await host.pull(version);
            // Another pull may have applied these already.
            if (this.destroyed || getSyncedVersion(this.view.state) !== version || !updates?.length) {
                return;
            }

            this.view.dispatch(receiveUpdates(this.view.state, updates.map(update => ({
                clientID: update.clientId,
                changes: ChangeSet.fromJSON(update.changes),
            }))));
        }

        destroy() {
            this.destroyed = true;
            if (current === this) {
                current = null;
            }
        }
    });

    return {
        extension: [collab({ startVersion, clientID }), plugin],
        pull: () => current?.pull(),
    };
}
