import { isolateHistory } from "@codemirror/commands";

// The C# side decides what to comment or uncomment. The result is applied only if the document hasn't changed meanwhile.
async function toggleCommentAsync(view, dotnet) {
    const doc = view.state.doc;
    const { from, to } = view.state.selection.main;
    const toggle = await dotnet.invokeMethodAsync("ToggleComment", doc.toString(), from, to);
    if (!toggle || view.state.doc !== doc) {
        return;
    }

    view.dispatch({
        changes: { from: toggle.edit.from, to: toggle.edit.to, insert: toggle.edit.insert },
        selection: { anchor: toggle.selectionFrom, head: toggle.selectionTo },
        scrollIntoView: true,
        userEvent: "input.comment",
        annotations: isolateHistory.of("full"),
    });
}

export function toggleComment(dotnet) {
    return view => {
        toggleCommentAsync(view, dotnet);
        return true;
    };
}
