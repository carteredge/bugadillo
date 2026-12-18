import { StateEffect, StateField } from "@codemirror/state";
import { Decoration, EditorView, ViewPlugin } from "@codemirror/view";

// Ranges C# finds in the note (misspelled words, broken links) get a wavy underline in the given color. The whole note
// is sent a moment after typing stops, and the answer is shown only if the note hasn't changed since. Meanwhile, the
// underlines move with the text. With recheckOnFocus, the note is also checked again whenever the editor gets focus,
// for answers that depend on other files.
export function checkedRanges({ check, delay, className, color, recheckOnFocus = false }) {
    const setRanges = StateEffect.define();
    const mark = Decoration.mark({ class: className });

    const ranges = StateField.define({
        create: () => Decoration.none,
        update(decorations, transaction) {
            for (const effect of transaction.effects) {
                if (effect.is(setRanges)) {
                    return Decoration.set(effect.value.map(range => mark.range(range.start, range.end)), true);
                }
            }

            return decorations.map(transaction.changes);
        },
        provide: field => EditorView.decorations.from(field),
    });

    const theme = EditorView.theme({
        [`.${className}`]: {
            textDecoration: `underline wavy ${color}`,
            textDecorationSkipInk: "none",
            textUnderlineOffset: "3px",
        },
    });

    // Loading a note replaces the editor's state and with it this plugin, so `current` is whichever instance is live.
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
            } else if (recheckOnFocus && update.focusChanged && update.view.hasFocus) {
                this.schedule(0);
            }
        }

        schedule(wait) {
            clearTimeout(this.timer);
            this.timer = setTimeout(() => this.run(), wait);
        }

        async run() {
            clearTimeout(this.timer);
            const doc = this.view.state.doc;
            const found = await check(doc.toString());
            if (!this.destroyed && this.view.state.doc === doc && found) {
                this.view.dispatch({ effects: setRanges.of(found) });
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

    return { extension: [ranges, theme, plugin], recheck: () => current?.run() };
}
