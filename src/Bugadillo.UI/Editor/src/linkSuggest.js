import { acceptCompletion, autocompletion, closeCompletion, moveCompletionSelection } from "@codemirror/autocomplete";
import { syntaxTree } from "@codemirror/language";
import { Prec } from "@codemirror/state";
import { EditorView, keymap } from "@codemirror/view";

// Suggestions while a link is typed (docs/design.md, "Link suggestions"). C# lists the notes and headings
// (LinkSuggestions); CodeMirror filters them fuzzily as the user types and draws the list.
//
// - "[" starts a list of notes by title; picking one writes [Title](relative/path.md).
// - "[Title#" lists that note's headings, and "[#" this note's; picking one writes [Heading](path.md#anchor).
// - Between "](" and ")", the list suggests the link alone: notes, or after "#", headings.

const textBefore = /(^|[^!\\])\[([^[\]\n]*)$/;
const destinationBefore = /\]\(([^()\s<>]*)$/;
const textQuery = /^[^[\]#\n]*$/;
const destinationQuery = /^[^()\s<>#]*$/;
const codeNodes = new Set(["InlineCode", "FencedCode", "CodeBlock", "CodeText", "CommentBlock", "HTMLBlock"]);

const escapeText = text => text.replace(/[\\[\]]/g, "\\$&");

// What is being typed at the cursor: link text after "[", or a destination after "](". Null for anything else,
// including footnotes ("[^"), images ("!["), escaped brackets, and the text of a link that's already closed.
export function linkContext(before, after) {
    const destination = destinationBefore.exec(before);
    if (destination) {
        const path = destination[1];
        const hash = path.indexOf("#");
        return hash < 0
            ? { kind: "destinationNote", start: before.length - path.length, query: path }
            : { kind: "destinationHeading", start: before.length - path.length, link: path.slice(0, hash), query: path.slice(hash + 1) };
    }

    const text = textBefore.exec(before);
    if (!text || text[2].startsWith("^") || after.startsWith("]")) {
        return null;
    }

    const typed = text[2];
    const start = before.length - typed.length - 1;
    const hash = typed.indexOf("#");
    return hash < 0
        ? { kind: "textNote", start, query: typed }
        : { kind: "textHeading", start, name: typed.slice(0, hash), query: typed.slice(hash + 1) };
}

function isInCode(state, position) {
    for (let node = syntaxTree(state).resolveInner(position, -1); node; node = node.parent) {
        if (codeNodes.has(node.name)) {
            return true;
        }
    }

    return false;
}

// Replaces from..to with the text and puts the cursor after it.
function replacing(from, insert) {
    return (view, _completion, _from, to) => view.dispatch({
        changes: { from, to, insert },
        selection: { anchor: from + insert.length },
        userEvent: "input.complete",
    });
}

// CodeMirror sorts by match score, then by label. Headings keep the order they have in the note when the scores are
// equal; boosts only go down to -99.
const inNoteOrder = index => -Math.min(index, 99);

function options(found, kind, lineStart) {
    const start = lineStart + kind.start;
    switch (kind.kind) {
        case "textNote":
            return found.map(note => ({ label: note.title, detail: note.location, apply: replacing(start, `[${escapeText(note.title)}](${note.link})`) }));
        case "textHeading":
            return found.map((heading, index) => ({ label: heading.text, detail: heading.location, boost: inNoteOrder(index), apply: replacing(start, `[${escapeText(heading.text)}](${heading.link})`) }));
        case "destinationNote":
            return found.map(note => ({ label: note.link, detail: note.title, apply: replacing(start, note.link) }));
        default:
            return found.map((heading, index) => ({ label: heading.text, detail: heading.location, boost: inNoteOrder(index), apply: replacing(start, heading.link) }));
    }
}

// suggest has notes(), headingsByName(text, name), and headingsByLink(text, link), each answering from C#.
export function linkSource(suggest) {
    return async context => {
        const line = context.state.doc.lineAt(context.pos);
        const before = line.text.slice(0, context.pos - line.from);
        const after = line.text.slice(context.pos - line.from);
        const kind = linkContext(before, after);
        if (!kind || isInCode(context.state, context.pos)) {
            return null;
        }

        const text = () => context.state.doc.toString();
        const found = await (kind.kind === "textNote" || kind.kind === "destinationNote"
            ? suggest.notes()
            : kind.kind === "textHeading" ? suggest.headingsByName(text(), kind.name) : suggest.headingsByLink(text(), kind.link));
        if (context.aborted || !found?.length) {
            return null;
        }

        const isDestination = kind.kind.startsWith("destination");
        return {
            from: context.pos - kind.query.length,
            options: options(found, kind, line.from),
            validFor: isDestination ? destinationQuery : textQuery,
        };
    };
}

// Takes precedence over the editor's own Enter, Tab, Escape, and arrow keys, but only while the list is open.
const completionKeys = Prec.highest(keymap.of([
    { key: "Enter", run: acceptCompletion },
    { key: "Tab", run: acceptCompletion },
    { key: "Escape", run: closeCompletion },
    { key: "ArrowDown", run: moveCompletionSelection(true) },
    { key: "ArrowUp", run: moveCompletionSelection(false) },
    { key: "PageDown", run: moveCompletionSelection(true, "page") },
    { key: "PageUp", run: moveCompletionSelection(false, "page") },
]));

const suggestionTheme = EditorView.theme({
    ".cm-tooltip.cm-tooltip-autocomplete": {
        border: "1px solid var(--border)",
        backgroundColor: "var(--background)",
        boxShadow: "0 2px 8px var(--popup-shadow)",
        fontFamily: "'Segoe UI', sans-serif",
    },
    ".cm-tooltip.cm-tooltip-autocomplete > ul": {
        fontFamily: "inherit",
        maxHeight: "16em",
    },
    ".cm-tooltip.cm-tooltip-autocomplete > ul > li": {
        padding: "0.15rem 0.5rem",
    },
    ".cm-tooltip.cm-tooltip-autocomplete > ul > li[aria-selected]": {
        backgroundColor: "var(--selection-accent)",
        color: "var(--text)",
    },
    ".cm-completionDetail": {
        marginLeft: "0.75rem",
        color: "var(--muted-text)",
        fontStyle: "normal",
    },
    ".cm-completionMatchedText": {
        textDecoration: "none",
        fontWeight: "600",
    },
});

export function linkSuggestions(suggest) {
    return [
        autocompletion({ override: [linkSource(suggest)], defaultKeymap: false, icons: false }),
        completionKeys,
        suggestionTheme,
    ];
}
