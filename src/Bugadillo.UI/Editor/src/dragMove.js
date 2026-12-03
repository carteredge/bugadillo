import { StateEffect, StateField } from "@codemirror/state";
import { Decoration, EditorView, WidgetType } from "@codemirror/view";

// CodeMirror moves dragged text with the browser's native drag and drop, which doesn't complete inside the app's
// WebView2 host; CodeMirror then falls back to starting a new selection. This moves the text with mouse events instead.

const setDropPosition = StateEffect.define();

class DropCaret extends WidgetType {
    eq() {
        return true;
    }

    toDOM() {
        const caret = document.createElement("span");
        caret.className = "bd-drop-caret";
        return caret;
    }
}

const dropCaret = Decoration.widget({ widget: new DropCaret(), side: 1 });

const dropPosition = StateField.define({
    create: () => null,
    update(position, transaction) {
        for (const effect of transaction.effects) {
            if (effect.is(setDropPosition)) {
                return effect.value;
            }
        }

        return position === null ? null : transaction.changes.mapPos(position);
    },
    provide: field => EditorView.decorations.from(field, position =>
        position === null ? Decoration.none : Decoration.set([dropCaret.range(position)])),
});

function positionAt(view, event) {
    return view.posAtCoords({ x: event.clientX, y: event.clientY }, false);
}

// Positions at the selection's edges count only if the pointer is over the selected text itself.
function pressedInSelection(view, event) {
    const { main } = view.state.selection;
    if (main.empty || event.button !== 0 || event.detail !== 1 || event.shiftKey || event.altKey || event.ctrlKey) {
        return false;
    }

    const position = view.posAtCoords({ x: event.clientX, y: event.clientY });
    if (position === null || position < main.from || position > main.to) {
        return false;
    }

    if (position === main.from) {
        return event.clientX >= (view.coordsAtPos(position, 1)?.left ?? Infinity);
    }

    if (position === main.to) {
        return event.clientX <= (view.coordsAtPos(position, -1)?.right ?? -Infinity);
    }

    return true;
}

function dropText(view, range, position, copy) {
    if (!copy && position >= range.from && position <= range.to) {
        view.dispatch({ effects: setDropPosition.of(null) });
        return;
    }

    const text = view.state.sliceDoc(range.from, range.to);
    const insertion = { from: position, insert: text };
    const changes = view.state.changes(copy ? insertion : [{ from: range.from, to: range.to }, insertion]);
    view.dispatch({
        changes,
        selection: { anchor: changes.mapPos(position, -1), head: changes.mapPos(position, 1) },
        effects: setDropPosition.of(null),
        scrollIntoView: true,
        userEvent: copy ? "input.drop" : "move.drop",
    });
}

// How far the pointer is past the edge margin: negative above the top, positive below the bottom, zero between.
function edgeDepth(view, event, scrollMargin) {
    const { top, bottom } = view.scrollDOM.getBoundingClientRect();
    if (event.clientY < top + scrollMargin) {
        return event.clientY - (top + scrollMargin);
    }

    if (event.clientY > bottom - scrollMargin) {
        return event.clientY - (bottom - scrollMargin);
    }

    return 0;
}

// The speed grows the further the pointer goes into the margin or past the editor, as in most editors.
function startEdgeScrolling(view, scrollMargin, latestEvent) {
    let frame = 0;
    const step = () => {
        const depth = edgeDepth(view, latestEvent(), scrollMargin);
        if (depth !== 0) {
            view.scrollDOM.scrollTop += Math.sign(depth) * Math.ceil(Math.abs(depth) / 4);
            view.dispatch({ effects: setDropPosition.of(positionAt(view, latestEvent())) });
        }

        frame = requestAnimationFrame(step);
    };

    frame = requestAnimationFrame(step);
    return () => cancelAnimationFrame(frame);
}

function trackDrag(view, pressEvent, { dragThreshold, scrollMargin }) {
    const range = view.state.selection.main;
    let dragging = false;
    let lastEvent = pressEvent;
    let stopEdgeScrolling = () => {};

    const stop = () => {
        stopEdgeScrolling();
        document.removeEventListener("mousemove", move);
        document.removeEventListener("mouseup", release);
        document.removeEventListener("keydown", cancelOnEscape, true);
    };

    const cancel = () => {
        stop();
        view.dispatch({ effects: setDropPosition.of(null) });
    };

    function move(event) {
        if (event.buttons === 0) {
            cancel();
            return;
        }

        lastEvent = event;
        const distance = Math.hypot(event.clientX - pressEvent.clientX, event.clientY - pressEvent.clientY);
        if (!dragging && distance < dragThreshold) {
            return;
        }

        if (!dragging) {
            dragging = true;
            stopEdgeScrolling = startEdgeScrolling(view, scrollMargin, () => lastEvent);
        }

        view.dispatch({ effects: setDropPosition.of(positionAt(view, event)) });
    }

    function release(event) {
        stop();
        if (dragging) {
            dropText(view, range, positionAt(view, event), event.ctrlKey);
        } else {
            view.dispatch({ selection: { anchor: positionAt(view, event) }, userEvent: "select.pointer" });
        }
    }

    function cancelOnEscape(event) {
        if (event.key === "Escape") {
            event.preventDefault();
            event.stopPropagation();
            cancel();
        }
    }

    document.addEventListener("mousemove", move);
    document.addEventListener("mouseup", release);
    document.addEventListener("keydown", cancelOnEscape, true);
}

const dropCaretTheme = EditorView.theme({
    ".bd-drop-caret": {
        position: "relative",
    },
    ".bd-drop-caret::after": {
        content: "''",
        position: "absolute",
        left: "-1px",
        top: "0",
        height: "1.2em",
        borderLeft: "2px solid var(--editor-caret)",
        pointerEvents: "none",
    },
});

export function dragMove(settings) {
    return [
        dropPosition,
        dropCaretTheme,
        EditorView.domEventHandlers({
            mousedown(event, view) {
                if (!pressedInSelection(view, event)) {
                    return false;
                }

                event.preventDefault();
                view.focus();
                trackDrag(view, event, settings);
                return true;
            },
        }),
    ];
}
