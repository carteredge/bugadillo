import { EditorView } from "@codemirror/view";
import { syntaxTree } from "@codemirror/language";
import { isolateHistory } from "@codemirror/commands";
import { Transaction } from "@codemirror/state";

const footnoteEvent = "input.footnote";
const completeFootnote = /\[\^[^\]\s]+\]/g;
const htmlComment = /<!--[\s\S]*?-->/g;
const definitionStart = /^ {0,3}\[\^[^\]\s]+\]:/;
const literalTextNodes = new Set(["FencedCode", "CodeBlock", "InlineCode", "CodeText", "HTMLBlock", "HTMLTag", "CommentBlock", "Comment"]);

// Mirrors MarkdownInHtml in C#: an HTML block whose opening tag has a `markdown` attribute holds Markdown.
const markdownBlockStart = /^ {0,3}<(?!(?:pre|script|style|textarea)\b)[A-Za-z][A-Za-z0-9-]*(?:\s+[^\s"'=<>/]+(?:\s*=\s*(?:"[^"]*"|'[^']*'|[^\s"'=<>`]+))?)*?\s+markdown(?:\s*=\s*(?:"[^"]*"|'[^']*'|[^\s"'=<>`]+))?(?=[\s>])/i;

function holdsMarkdown(state, node) {
    return node.name === "HTMLBlock" && markdownBlockStart.test(state.doc.lineAt(node.from).text);
}

// The footnotes in reading order. A change to it (adding, removing, or moving a footnote) triggers clean-up.
// Commented-out footnotes don't count, so commenting one out is handled like deleting it.
function footnoteSequence(text) {
    return (text.replace(htmlComment, "").match(completeFootnote) ?? []).join("");
}

export function isInLiteralText(state, position) {
    for (let node = syntaxTree(state).resolveInner(position, -1); node; node = node.parent) {
        if (literalTextNodes.has(node.name) && !holdsMarkdown(state, node)) {
            return true;
        }
    }

    return false;
}

function isInFootnoteDefinition(state) {
    let line = state.doc.lineAt(state.selection.main.head);
    while (line.text.trim().length > 0) {
        if (definitionStart.test(line.text)) {
            return true;
        }

        if (line.number === 1) {
            return false;
        }

        line = state.doc.line(line.number - 1);
    }

    return false;
}

// Each footnote edit is its own undo step.
function dispatchEdit(view, edit) {
    view.dispatch({
        changes: { from: edit.from, to: edit.to, insert: edit.insert },
        selection: edit.cursor == null ? undefined : { anchor: edit.cursor },
        scrollIntoView: edit.cursor != null,
        userEvent: footnoteEvent,
        annotations: isolateHistory.of("full"),
    });
}

// The C# side computes every footnote edit. A result is applied only if the document hasn't changed while waiting.
async function applyEdit(view, dotnet, method, ...args) {
    const doc = view.state.doc;
    const edit = await dotnet.invokeMethodAsync(method, doc.toString(), ...args);
    if (edit && view.state.doc === doc) {
        dispatchEdit(view, edit);
    }
}

export async function insertFootnote(view, dotnet, start, end) {
    const doc = view.state.doc;
    const insertion = await dotnet.invokeMethodAsync("InsertFootnote", doc.toString(), start, end);
    if (insertion && view.state.doc === doc) {
        dispatchEdit(view, insertion.reference);
        dispatchEdit(view, insertion.definition);
    }
}

async function returnToReference(view, dotnet) {
    const doc = view.state.doc;
    const position = await dotnet.invokeMethodAsync("FootnoteReferenceEnd", doc.toString(), view.state.selection.main.head);
    if (position == null || view.state.doc !== doc) {
        return;
    }

    view.dispatch({ selection: { anchor: position }, scrollIntoView: true });
}

// Clean-up runs when footnotes are added, removed, or moved (including by commenting or uncommenting them),
// and waits until editing pauses, so retyping a reference character by character doesn't trigger it.
function cleanUpAfterFootnoteChanges(dotnet, delay) {
    let textBeforeChange = null;
    let timer = null;

    return EditorView.updateListener.of(update => {
        // Edits from another tab on the same note are cleaned up there, so only this editor's own edits count.
        const isOwnOrHistoryEdit = update.transactions.some(transaction => transaction.annotation(Transaction.remote)
            || transaction.isUserEvent(footnoteEvent) || transaction.isUserEvent("undo") || transaction.isUserEvent("redo"));
        if (!update.docChanged || isOwnOrHistoryEdit) {
            return;
        }

        const previousText = update.startState.doc.toString();
        const footnotesChanged = footnoteSequence(update.state.doc.toString()) !== footnoteSequence(previousText);
        if (textBeforeChange === null && footnotesChanged) {
            textBeforeChange = previousText;
        }

        if (textBeforeChange === null) {
            return;
        }

        clearTimeout(timer);

        // A cut footnote is likely being moved, so clean-up waits for the next edit instead of a pause. When that
        // edit is the paste, the footnote is compared with the text from before the cut and keeps its definition.
        const isCut = update.transactions.some(transaction => transaction.isUserEvent("delete.cut"));
        if (isCut && footnotesChanged) {
            return;
        }

        timer = setTimeout(() => {
            const before = textBeforeChange;
            textBeforeChange = null;
            applyEdit(update.view, dotnet, "CleanUpFootnotes", before);
        }, delay);
    });
}

export function footnotes(dotnet, cleanupDelay) {
    return [
        EditorView.inputHandler.of((view, from, to, text) => {
            const typedFootnoteStart = text === "^" && from > 0 && view.state.sliceDoc(from - 1, from) === "[";
            if (!typedFootnoteStart || isInLiteralText(view.state, from)) {
                return false;
            }

            // The ^ is typed normally first, so undo can return to the plain "[^" the user typed.
            view.dispatch({ changes: { from, to, insert: text }, selection: { anchor: from + 1 }, userEvent: "input.type" });
            insertFootnote(view, dotnet, from - 1, from + 1);
            return true;
        }),
        EditorView.domEventHandlers({
            keydown(event, view) {
                if (event.key !== "Escape" || !isInFootnoteDefinition(view.state)) {
                    return false;
                }

                event.preventDefault();
                returnToReference(view, dotnet);
                return true;
            },
        }),
        cleanUpAfterFootnoteChanges(dotnet, cleanupDelay),
    ];
}
