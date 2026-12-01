import { EditorState } from "@codemirror/state";
import { EditorView, drawSelection, keymap } from "@codemirror/view";
import { defaultKeymap, history, historyKeymap, indentWithTab } from "@codemirror/commands";
import { defaultHighlightStyle, syntaxHighlighting } from "@codemirror/language";
import { markdown } from "@codemirror/lang-markdown";
import { extraSyntaxHighlighting, markdownExtensions } from "./markdownSyntax.js";
import { footnotes } from "./footnotes.js";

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
        padding: "1rem 1.5rem",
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
                keymap.of([...defaultKeymap, ...historyKeymap, indentWithTab]),
                EditorView.contentAttributes.of({ spellcheck: "false", "aria-label": "Note text" }),
                theme,
            ],
        }),
    });

    return {
        getText: () => view.state.doc.toString(),
        focus: () => view.focus(),
        destroy: () => view.destroy(),
    };
}
