import { isolateHistory } from "@codemirror/commands";

// C# decides the edit from the text and selection, and returns it with the selection to show afterwards (or null
// to do nothing). The edit is applied as one undo step, and only if the note hasn't changed while waiting.
export async function applyFromCSharp(view, dotnet, method, userEvent, ...extraArgs) {
    const doc = view.state.doc;
    const { from, to } = view.state.selection.main;
    const result = await dotnet.invokeMethodAsync(method, doc.toString(), from, to, ...extraArgs);
    if (!result || view.state.doc !== doc) {
        return;
    }

    view.dispatch({
        changes: { from: result.edit.from, to: result.edit.to, insert: result.edit.insert },
        selection: { anchor: result.selectionFrom, head: result.selectionTo },
        scrollIntoView: true,
        userEvent,
        annotations: isolateHistory.of("full"),
    });
}

export function textCommand(dotnet, method, userEvent, ...extraArgs) {
    return view => {
        applyFromCSharp(view, dotnet, method, userEvent, ...extraArgs);
        return true;
    };
}
