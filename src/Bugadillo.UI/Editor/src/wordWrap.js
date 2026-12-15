import { Compartment } from "@codemirror/state";
import { EditorView } from "@codemirror/view";

const wrapping = new Compartment();

export function wordWrap(enabled = true) {
    return wrapping.of(enabled ? EditorView.lineWrapping : []);
}

export function isWordWrapping(state) {
    return wrapping.get(state) === EditorView.lineWrapping;
}

export function toggleWordWrap(view) {
    view.dispatch({ effects: wrapping.reconfigure(isWordWrapping(view.state) ? [] : EditorView.lineWrapping) });
    return true;
}
