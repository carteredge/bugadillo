import { EditorState } from "@codemirror/state";
import { EditorView, drawSelection, keymap } from "@codemirror/view";
import { history, redoDepth, undoDepth } from "@codemirror/commands";
import { defaultHighlightStyle, syntaxHighlighting } from "@codemirror/language";
import { markdown } from "@codemirror/lang-markdown";
import { extraSyntaxHighlighting, markdownExtensions } from "./markdownSyntax.js";
import { footnotes } from "./footnotes.js";
import { editorKeymap, shortcutLabels } from "./keymap.js";
import { findPanel } from "./findPanel.js";
import { lineSelectionMargin } from "./lineSelection.js";
import { dragMove } from "./dragMove.js";
import { editorCommands } from "./commands.js";
import { isWordWrapping, wordWrap } from "./wordWrap.js";
import { contextMenu } from "./contextMenu.js";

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
    const commands = editorCommands(dotnet);
    const view = new EditorView({
        parent,
        state: EditorState.create({
            doc: text,
            extensions: [
                history(),
                drawSelection(),
                wordWrap,
                markdown({ extensions: markdownExtensions }),
                syntaxHighlighting(extraSyntaxHighlighting),
                syntaxHighlighting(defaultHighlightStyle, { fallback: true }),
                footnotes(dotnet, options.footnoteCleanupDelay),
                findPanel(shortcutLabels(options.shortcuts), dotnet, options.findMatchCountLimit),
                lineSelectionMargin,
                dragMove({ dragThreshold: options.dragThreshold, scrollMargin: options.dragScrollMargin }),
                keymap.of(editorKeymap(options.shortcuts, commands)),
                contextMenu(dotnet),
                EditorView.contentAttributes.of({ spellcheck: "false", "aria-label": "Note text" }),
                theme,
            ],
        }),
    });

    // Menus and toolbar buttons take focus, so the editor gets it back before a command runs.
    function runCommand(name, args) {
        const command = commands[name];
        if (!command) {
            console.error(`The editor has no "${name}" command.`);
            return false;
        }

        view.focus();
        return command(view, args ?? undefined);
    }

    return {
        getText: () => view.state.doc.toString(),
        focus: () => view.focus(),
        remeasure: () => view.requestMeasure(),
        runCommand,
        snapshot: () => ({
            text: view.state.doc.toString(),
            selectionFrom: view.state.selection.main.from,
            selectionTo: view.state.selection.main.to,
            undoDepth: undoDepth(view.state),
            redoDepth: redoDepth(view.state),
            wordWrap: isWordWrapping(view.state),
        }),
        destroy: () => view.destroy(),
    };
}
