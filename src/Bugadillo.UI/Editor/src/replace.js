import { EditorView } from "@codemirror/view";

// Runs a view command without applying what it dispatches, and returns the transaction it would have made.
// The probe inherits everything else from the real view, so the command reads the real state.
function dryRun(view, command) {
    let transaction = null;
    const probe = Object.create(view, {
        dispatch: { value: (...specs) => { transaction = view.state.update(...specs); } },
    });
    command(probe);
    return transaction;
}

async function replacePreservingCase(view, command, dotnet) {
    const startState = view.state;
    const transaction = dryRun(view, command);
    if (!transaction) {
        return;
    }

    if (!transaction.docChanged) {
        view.dispatch(transaction);
        return;
    }

    const ranges = [];
    const matches = [];
    const replacements = [];
    transaction.changes.iterChanges((from, to, _insertedFrom, _insertedTo, inserted) => {
        ranges.push({ from, to });
        matches.push(startState.sliceDoc(from, to));
        replacements.push(inserted.toString());
    });

    const adjusted = await dotnet.invokeMethodAsync("PreserveCase", matches, replacements);
    if (view.state.doc !== startState.doc) {
        return;
    }

    const changes = startState.changes(ranges.map((range, idx) => ({ ...range, insert: adjusted[idx] })));
    const selection = transaction.selection?.map(transaction.changes.invert(startState.doc)).map(changes);
    view.dispatch({
        changes,
        selection,
        effects: transaction.effects.filter(effect => effect.is(EditorView.announce)),
        scrollIntoView: Boolean(selection),
        userEvent: transaction.isUserEvent("input.replace.all") ? "input.replace.all" : "input.replace",
    });
}

export function runReplace(view, command, dotnet, preserveCase) {
    if (preserveCase) {
        replacePreservingCase(view, command, dotnet);
    } else {
        command(view);
    }
}
