import { StateEffect, StateField } from "@codemirror/state";
import { Decoration, EditorView, ViewPlugin } from "@codemirror/view";

// Misspelled words get a wavy underline. C# decides what's misspelled (SpellChecker): the whole note is sent a
// moment after typing stops, and the answer is shown only if the note hasn't changed since. Meanwhile, the
// underlines move with the text.

const setMisspellings = StateEffect.define();
const misspelledMark = Decoration.mark({ class: "bd-misspelled" });

const misspellings = StateField.define({
    create: () => Decoration.none,
    update(decorations, transaction) {
        for (const effect of transaction.effects) {
            if (effect.is(setMisspellings)) {
                return Decoration.set(effect.value.map(range => misspelledMark.range(range.start, range.end)), true);
            }
        }

        return decorations.map(transaction.changes);
    },
    provide: field => EditorView.decorations.from(field),
});

const misspellingTheme = EditorView.theme({
    ".bd-misspelled": {
        textDecoration: "underline wavy var(--misspelling-underline)",
        textDecorationSkipInk: "none",
        textUnderlineOffset: "3px",
    },
});

// Loading a note replaces the editor's state and with it this plugin, so `current` is whichever instance is live.
export function spellcheck(check, delay) {
    let current = null;

    const plugin = ViewPlugin.fromClass(class {
        constructor(view) {
            this.view = view;
            this.timer = null;
            this.destroyed = false;
            current = this;
            this.schedule(0);
        }

        update(update) {
            if (update.docChanged) {
                this.schedule(delay);
            }
        }

        schedule(wait) {
            clearTimeout(this.timer);
            this.timer = setTimeout(() => this.run(), wait);
        }

        async run() {
            clearTimeout(this.timer);
            const doc = this.view.state.doc;
            const ranges = await check(doc.toString());
            if (!this.destroyed && this.view.state.doc === doc && ranges) {
                this.view.dispatch({ effects: setMisspellings.of(ranges) });
            }
        }

        destroy() {
            clearTimeout(this.timer);
            this.destroyed = true;
            if (current === this) {
                current = null;
            }
        }
    });

    return { extension: [misspellings, misspellingTheme, plugin], recheck: () => current?.run() };
}
