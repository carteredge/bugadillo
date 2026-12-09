// Cut, copy, and paste for the Edit menu. The keyboard shortcuts are handled by the web view itself; menu clicks
// go through the host's clipboard, because the web view only lets a key press read the clipboard.
// With nothing selected, cut and copy take the whole line, as Ctrl + X and Ctrl + C do in the editor.

function selectionOrLine(state) {
    const selection = state.selection.main;
    if (!selection.empty) {
        return { from: selection.from, to: selection.to, text: state.sliceDoc(selection.from, selection.to) };
    }

    const line = state.doc.lineAt(selection.head);
    return { from: line.from, to: Math.min(line.to + 1, state.doc.length), text: line.text + state.lineBreak };
}

export function copyToClipboard(dotnet) {
    return view => {
        dotnet.invokeMethodAsync("SetClipboardText", selectionOrLine(view.state).text);
        return true;
    };
}

export function cutToClipboard(dotnet) {
    return view => {
        const { from, to, text } = selectionOrLine(view.state);
        dotnet.invokeMethodAsync("SetClipboardText", text);
        view.dispatch({ changes: { from, to }, selection: { anchor: from }, scrollIntoView: true, userEvent: "delete.cut" });
        return true;
    };
}

async function paste(view, dotnet) {
    const text = await dotnet.invokeMethodAsync("GetClipboardText");
    if (text) {
        view.dispatch(view.state.update(view.state.replaceSelection(text), { scrollIntoView: true, userEvent: "input.paste" }));
    }
}

export function pasteFromClipboard(dotnet) {
    return view => {
        paste(view, dotnet);
        return true;
    };
}
