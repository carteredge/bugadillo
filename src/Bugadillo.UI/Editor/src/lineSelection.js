import { EditorView, gutter } from "@codemirror/view";

function lineEnd(view, block) {
    return Math.min(block.to + 1, view.state.doc.length);
}

export function selectLines(view, anchorBlock, headBlock) {
    const forward = headBlock.from >= anchorBlock.from;
    view.dispatch({
        selection: {
            anchor: forward ? anchorBlock.from : lineEnd(view, anchorBlock),
            head: forward ? lineEnd(view, headBlock) : headBlock.from,
        },
        userEvent: "select.pointer",
    });
}

// Clicking selects the whole line, including its line break; dragging extends the selection line by line, and
// Shift + click extends it from the current selection's anchor.
export function startLineSelection(view, block, event) {
    if (event.button !== 0) {
        return false;
    }

    event.preventDefault();
    view.focus();
    const anchorBlock = event.shiftKey ? view.lineBlockAt(view.state.selection.main.anchor) : block;
    selectLines(view, anchorBlock, block);

    const move = moveEvent => selectLines(view, anchorBlock, view.lineBlockAtHeight(moveEvent.clientY - view.documentTop));
    const release = () => {
        document.removeEventListener("mousemove", move);
        document.removeEventListener("mouseup", release);
    };
    document.addEventListener("mousemove", move);
    document.addEventListener("mouseup", release);
    return true;
}

const marginTheme = EditorView.theme({
    ".cm-gutters": {
        backgroundColor: "transparent",
        border: "none",
    },
    ".bd-line-select-margin": {
        width: "1.25rem",
        cursor: "default",
    },
});

export const lineSelectionMargin = [
    gutter({
        class: "bd-line-select-margin",
        renderEmptyElements: true,
        domEventHandlers: { mousedown: startLineSelection },
    }),
    marginTheme,
];
