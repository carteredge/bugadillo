import { StateEffect, StateField } from "@codemirror/state";
import { Decoration, EditorView } from "@codemirror/view";

export const setSearchArea = StateEffect.define();

const areaMark = Decoration.mark({ class: "bd-search-area" });

function areaDecorations(area) {
    if (!area) {
        return Decoration.none;
    }

    const marks = area.filter(range => range.to > range.from).map(range => areaMark.range(range.from, range.to));
    return Decoration.set(marks, true);
}

export const searchArea = StateField.define({
    create: () => null,
    update(area, transaction) {
        for (const effect of transaction.effects) {
            if (effect.is(setSearchArea)) {
                return effect.value;
            }
        }

        if (!area || !transaction.docChanged) {
            return area;
        }

        return area.map(range => ({
            from: transaction.changes.mapPos(range.from, -1),
            to: transaction.changes.mapPos(range.to, 1),
        }));
    },
    provide: field => EditorView.decorations.from(field, areaDecorations),
});

export function areaFromSelection(state) {
    const selected = state.selection.ranges.filter(range => !range.empty);
    if (selected.length > 0) {
        return selected.map(range => ({ from: range.from, to: range.to }));
    }

    const line = state.doc.lineAt(state.selection.main.head);
    return [{ from: line.from, to: line.to }];
}

// A search query filter. It is a single shared function because queries compare their filters by identity.
export function isInSearchArea(_match, state, from, to) {
    const area = state.field(searchArea, false);
    return !area || area.some(range => range.from <= from && to <= range.to);
}
