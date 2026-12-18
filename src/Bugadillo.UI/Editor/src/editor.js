import { EditorSelection, EditorState } from "@codemirror/state";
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
import { fileDrop } from "./fileDrop.js";
import { linkFollowing } from "./linkFollow.js";
import { spellcheck } from "./spellcheck.js";
import { brokenLinks } from "./brokenLinks.js";
import { linkSuggestions } from "./linkSuggest.js";
import { sync } from "./sync.js";

const defaultSpellcheckDelay = 500;
const defaultBrokenLinkDelay = 1000;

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

// Within the text, for a placement taken from another editor on the same note.
const clamp = (position, length) => Math.min(Math.max(position, 0), length);

// One tab's editor on a note. The text and its version come from the note's central copy in C#, which `sync`
// keeps it in step with; options.clientId names this tab to it. options.placement, from a tab moved from another
// window or reopened from the session, sets where the selection and the top of the view start. options.plain edits the
// file as plain text: no Markdown coloring, footnote tidying, link following, link suggestions, broken-link checks,
// dropped-file links, or spellcheck.
export function createEditor(parent, text, dotnet, options) {
    const placement = options.placement;
    const plain = options.plain === true;
    const commands = editorCommands(dotnet);
    const spelling = spellcheck(text => dotnet.invokeMethodAsync("CheckSpelling", text), options.spellcheckDelay ?? defaultSpellcheckDelay);
    const broken = brokenLinks(text => dotnet.invokeMethodAsync("FindBrokenLinks", text), options.brokenLinkDelay ?? defaultBrokenLinkDelay);
    const suggest = {
        notes: () => dotnet.invokeMethodAsync("SuggestNotes"),
        headingsByName: (text, name) => dotnet.invokeMethodAsync("SuggestHeadingsByName", text, name),
        headingsByLink: (text, link) => dotnet.invokeMethodAsync("SuggestHeadingsByLink", text, link),
    };
    const drop = fileDrop(
        options.postDroppedFiles,
        (address, droppedFileName, linkText) => dotnet.invokeMethodAsync("WebAddressDropped", address, droppedFileName, linkText),
    );
    const synced = sync(
        {
            push: (version, updates) => dotnet.invokeMethodAsync("PushUpdates", version, updates),
            pull: version => dotnet.invokeMethodAsync("PullUpdates", version),
        },
        options.version ?? 0,
        options.clientId,
    );

    const state = EditorState.create({
        doc: text,
        selection: placement ? EditorSelection.single(clamp(placement.anchor, text.length), clamp(placement.head, text.length)) : undefined,
        extensions: [
            history(),
            drawSelection(),
            wordWrap(options.wordWrap ?? true),
            ...(plain ? [] : [
                markdown({ extensions: markdownExtensions }),
                syntaxHighlighting(extraSyntaxHighlighting),
                syntaxHighlighting(defaultHighlightStyle, { fallback: true }),
                footnotes(dotnet, options.footnoteCleanupDelay),
            ]),
            findPanel(shortcutLabels(options.shortcuts), dotnet, options.findMatchCountLimit),
            lineSelectionMargin,
            ...(plain ? [] : [linkFollowing(url => dotnet.invokeMethodAsync("FollowLink", url)), linkSuggestions(suggest)]),
            dragMove({ dragThreshold: options.dragThreshold, scrollMargin: options.dragScrollMargin }),
            keymap.of(editorKeymap(options.shortcuts, commands)),
            contextMenu(dotnet),
            synced.extension,
            ...(plain ? [] : [drop.extension, spelling.extension, broken.extension]),
            EditorView.contentAttributes.of({ spellcheck: "false", "aria-label": plain ? "Text" : "Note text" }),
            theme,
        ],
    });

    const view = new EditorView({ parent, state });

    // A hidden editor (a tab that isn't showing) can't scroll and reads its scroll position as 0. So the top it was
    // given waits until it's shown, and while hidden it reports the top it last showed.
    const isShown = () => view.scrollDOM.clientHeight > 0;
    const topNow = () => view.lineBlockAtHeight(view.scrollDOM.scrollTop).from;
    let pendingTop = placement ? placement.top : null;
    let lastTop = 0;
    const showPendingTop = () => {
        if (pendingTop !== null && isShown()) {
            view.dispatch({ effects: EditorView.scrollIntoView(clamp(pendingTop, view.state.doc.length), { y: "start" }) });
            pendingTop = null;
        }
    };
    const reportedTop = () => {
        if (pendingTop !== null) {
            return clamp(pendingTop, view.state.doc.length);
        }

        return isShown() ? topNow() : lastTop;
    };
    view.scrollDOM.addEventListener("scroll", () => {
        if (isShown()) {
            lastTop = topNow();
        }
    });
    showPendingTop();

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
        remeasure: () => {
            view.requestMeasure();
            showPendingTop();
        },
        runCommand,
        pullUpdates: () => synced.pull(),
        insertAtDrop: insertedText => drop.insertAtDrop(view, insertedText),
        recheckSpelling: () => spelling.recheck(),
        // Applied only if the note is still the text C# worked from, as one undo step. With a cursor, the cursor
        // moves there; without one, it moves with the edit.
        applyEdit: (edit, expectedText) => {
            if (view.state.doc.toString() !== expectedText) {
                return false;
            }

            view.dispatch({
                changes: { from: edit.from, to: edit.to, insert: edit.insert },
                selection: edit.cursor == null ? undefined : { anchor: edit.cursor },
                userEvent: "input",
            });
            return true;
        },
        reveal: position => {
            const anchor = Math.min(position, view.state.doc.length);
            view.dispatch({ selection: { anchor }, effects: EditorView.scrollIntoView(anchor, { y: "start" }) });
            view.focus();
        },
        snapshot: () => ({
            text: view.state.doc.toString(),
            selectionFrom: view.state.selection.main.from,
            selectionTo: view.state.selection.main.to,
            undoDepth: undoDepth(view.state),
            redoDepth: redoDepth(view.state),
            wordWrap: isWordWrapping(view.state),
        }),
        // The selection, and the start of the line at the top of the view.
        placement: () => ({
            anchor: view.state.selection.main.anchor,
            head: view.state.selection.main.head,
            top: reportedTop(),
        }),
        destroy: () => view.destroy(),
    };
}
