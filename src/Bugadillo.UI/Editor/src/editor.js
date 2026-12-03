import { EditorState } from "@codemirror/state";
import { EditorView, drawSelection, keymap } from "@codemirror/view";
import { history } from "@codemirror/commands";
import { defaultHighlightStyle, syntaxHighlighting } from "@codemirror/language";
import { markdown } from "@codemirror/lang-markdown";
import { extraSyntaxHighlighting, markdownExtensions } from "./markdownSyntax.js";
import { footnotes } from "./footnotes.js";
import { editorKeymap, shortcutLabels } from "./keymap.js";
import { findPanel } from "./findPanel.js";
import { lineSelectionMargin } from "./lineSelection.js";
import { dragMove } from "./dragMove.js";

const theme = EditorView.theme({
    "&": {
        height: "100%",
        color: "var(--editor-text)",
        backgroundColor: "var(--editor-background)",
    },
    ".cm-scroller": {
        fontFamily: "var(--editor-font)",
        lineHeight: "1.6",
    },
    ".cm-content": {
        padding: "1rem 1.5rem 1rem 0.25rem",
        caretColor: "var(--editor-caret)",
    },
    "&.cm-focused": {
        outline: "none",
    },
});

export function createEditor(parent, text, dotnet, options) {
    const view = new EditorView({
        parent,
        state: EditorState.create({
            doc: text,
            extensions: [
                history(),
                drawSelection(),
                EditorView.lineWrapping,
                markdown({ extensions: markdownExtensions }),
                syntaxHighlighting(extraSyntaxHighlighting),
                syntaxHighlighting(defaultHighlightStyle, { fallback: true }),
                footnotes(dotnet, options.footnoteCleanupDelay),
                findPanel(shortcutLabels(options.shortcuts), dotnet, options.findMatchCountLimit),
                lineSelectionMargin,
                dragMove({ dragThreshold: options.dragThreshold, scrollMargin: options.dragScrollMargin }),
                keymap.of(editorKeymap(options.shortcuts, dotnet)),
                EditorView.contentAttributes.of({ spellcheck: "false", "aria-label": "Note text" }),
                theme,
            ],
        }),
    });

    return {
        getText: () => view.state.doc.toString(),
        focus: () => view.focus(),
        remeasure: () => view.requestMeasure(),
        destroy: () => view.destroy(),
    };
}
