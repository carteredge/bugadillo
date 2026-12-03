import { EditorView, runScopeHandlers } from "@codemirror/view";
import { StateEffect, StateField } from "@codemirror/state";
import {
    SearchQuery, closeSearchPanel, findNext, findPrevious, getSearchQuery, openSearchPanel, replaceAll, replaceNext,
    search, searchPanelOpen, setSearchQuery,
} from "@codemirror/search";
import { areaFromSelection, isInSearchArea, searchArea, setSearchArea } from "./searchArea.js";
import { runReplace } from "./replace.js";

const showReplace = StateEffect.define();
const panels = new WeakMap();

const selectedBySearch = StateField.define({
    create: () => false,
    update(selectedBySearch, transaction) {
        if (!transaction.selection) {
            return selectedBySearch;
        }

        return transaction.isUserEvent("select.search") || transaction.isUserEvent("input.replace");
    },
});

function querySpec(query) {
    const { search, replace, caseSensitive, regexp, wholeWord, literal, test } = query;
    return { search, replace, caseSensitive, regexp, wholeWord, literal, test };
}

function escapeForQuery(text, query) {
    return query.regexp ? text.replace(/[.*+?^${}()|[\]\\]/g, "\\$&") : text.replace(/\\/g, "\\\\");
}

// Text the user selected replaces the query. A match selected by find or replace doesn't, and neither does a
// selection over several lines, which is more likely meant for "Find in selection".
function searchTextFromSelection(state, query) {
    const selection = state.selection.main;
    if (selection.empty || state.field(selectedBySearch)) {
        return null;
    }

    const text = state.sliceDoc(selection.from, selection.to);
    return text.includes("\n") ? null : escapeForQuery(text, query);
}

function openPanel(view, expandReplace) {
    const previous = getSearchQuery(view.state);
    const selectedText = searchTextFromSelection(view.state, previous);
    if (!searchPanelOpen(view.state)) {
        openSearchPanel(view);
    }

    const query = selectedText === null ? previous : new SearchQuery({ ...querySpec(previous), search: selectedText });
    const effects = [setSearchQuery.of(query)];
    if (expandReplace) {
        effects.push(showReplace.of(true));
    }

    view.dispatch({ effects });
    panels.get(view)?.focusSearchField();
    return true;
}

export const openFind = view => openPanel(view, false);
export const openReplace = view => openPanel(view, true);

export function closeFind(view) {
    if (!searchPanelOpen(view.state)) {
        return false;
    }

    const query = new SearchQuery({ ...querySpec(getSearchQuery(view.state)), test: undefined });
    view.dispatch({ effects: [setSearchArea.of(null), setSearchQuery.of(query)] });
    closeSearchPanel(view);
    return true;
}

// Whether undo and redo pressed inside the find bar should act on the document rather than the focused field.
export function findBarEditedDocument(view) {
    return panels.get(view)?.documentEdited ?? false;
}

function element(tag, attributes = {}, children = []) {
    const node = document.createElement(tag);
    for (const [name, value] of Object.entries(attributes)) {
        if (name.startsWith("on")) {
            node.addEventListener(name.slice(2), value);
        } else {
            node.setAttribute(name, value);
        }
    }

    node.append(...children);
    return node;
}

function button(text, title, onclick, extraClass = "") {
    return element("button", { type: "button", class: `bd-find-button ${extraClass}`, title, "aria-label": title, onclick }, [text]);
}

function withShortcut(text, label) {
    return label ? `${text} (${label})` : text;
}

// Replaces @codemirror/search's default panel, which always shows the replace field. This one shows find only,
// with a button to expand it to find and replace.
class FindPanel {
    constructor(view, labels, dotnet, matchCountLimit) {
        this.view = view;
        this.dotnet = dotnet;
        this.matchCountLimit = matchCountLimit;
        this.query = getSearchQuery(view.state);
        this.documentEdited = false;
        panels.set(view, this);

        const fieldInput = () => {
            this.documentEdited = false;
            this.commit();
        };
        this.searchField = element("input", { type: "text", class: "bd-find-field", placeholder: "Find", "aria-label": "Find", "main-field": "true", oninput: fieldInput });
        this.replaceField = element("input", { type: "text", class: "bd-find-field", placeholder: "Replace", "aria-label": "Replace", oninput: fieldInput });

        this.caseToggle = this.optionToggle("Aa", "Match case", () => this.commit());
        this.wordToggle = this.optionToggle("ab", "Match whole word", () => this.commit(), "bd-find-whole-word");
        this.regexToggle = this.optionToggle(".*", "Use regular expression", () => this.commit());
        this.selectionToggle = this.optionToggle("≡", "Find in selection", () => this.commitSearchArea());
        this.preserveCaseToggle = this.optionToggle("AB", "Preserve case", () => {});

        this.status = element("span", { class: "bd-find-status", role: "status" });
        this.expandButton = button("", "", () => this.setExpanded(!this.expanded), "bd-find-expand");
        this.previousButton = button("↑", withShortcut("Previous match", labels.findPrevious), () => findPrevious(view));
        this.nextButton = button("↓", withShortcut("Next match", labels.findNext), () => findNext(view));
        this.replaceButton = button("Replace", "Replace", () => this.replace(replaceNext));
        this.replaceAllButton = button("All", "Replace all", () => this.replace(replaceAll));
        this.closeButton = button("×", "Close (Esc)", () => closeFind(view), "bd-find-close");

        this.replaceRow = element("div", { class: "bd-find-row" }, [
            this.replaceField,
            this.preserveCaseToggle,
            this.replaceButton,
            this.replaceAllButton,
        ]);

        this.dom = element("div", { class: "bd-find", onkeydown: event => this.keydown(event) }, [
            this.expandButton,
            element("div", { class: "bd-find-rows" }, [
                element("div", { class: "bd-find-row" }, [
                    this.searchField,
                    this.caseToggle,
                    this.wordToggle,
                    this.regexToggle,
                    this.selectionToggle,
                    this.status,
                    this.previousButton,
                    this.nextButton,
                ]),
                this.replaceRow,
            ]),
            this.closeButton,
        ]);

        this.setQuery(this.query);
        this.setExpanded(false);
    }

    get top() {
        return true;
    }

    optionToggle(text, title, onchange, extraClass = "") {
        const toggle = button(text, title, () => {
            this.setPressed(toggle, !this.isPressed(toggle));
            onchange();
        }, `bd-find-option ${extraClass}`);
        toggle.setAttribute("aria-pressed", "false");
        return toggle;
    }

    isPressed(toggle) {
        return toggle.getAttribute("aria-pressed") === "true";
    }

    setPressed(toggle, pressed) {
        toggle.setAttribute("aria-pressed", String(pressed));
    }

    setExpanded(expanded) {
        this.expanded = expanded;
        this.replaceRow.hidden = !expanded;
        const title = expanded ? "Hide replace" : "Show replace";
        this.expandButton.textContent = expanded ? "▾" : "▸";
        this.expandButton.title = title;
        this.expandButton.setAttribute("aria-label", title);
        this.expandButton.setAttribute("aria-expanded", String(expanded));
    }

    buildQuery() {
        return new SearchQuery({
            search: this.searchField.value,
            replace: this.replaceField.value,
            caseSensitive: this.isPressed(this.caseToggle),
            wholeWord: this.isPressed(this.wordToggle),
            regexp: this.isPressed(this.regexToggle),
            test: this.isPressed(this.selectionToggle) ? isInSearchArea : undefined,
        });
    }

    commit() {
        const query = this.buildQuery();
        if (!query.eq(this.query)) {
            this.view.dispatch({ effects: setSearchQuery.of(query) });
        }
    }

    // Turning the option on or off leaves the editor's selection as it is.
    commitSearchArea() {
        const area = this.isPressed(this.selectionToggle) ? areaFromSelection(this.view.state) : null;
        this.view.dispatch({ effects: [setSearchArea.of(area), setSearchQuery.of(this.buildQuery())] });
    }

    replace(command) {
        this.documentEdited = true;
        runReplace(this.view, command, this.dotnet, this.isPressed(this.preserveCaseToggle));
    }

    setQuery(query) {
        this.query = query;
        this.searchField.value = query.search;
        this.replaceField.value = query.replace;
        this.setPressed(this.caseToggle, query.caseSensitive);
        this.setPressed(this.wordToggle, query.wholeWord);
        this.setPressed(this.regexToggle, query.regexp);
        this.setPressed(this.selectionToggle, Boolean(query.test));
    }

    updateStatus() {
        if (!this.query.search) {
            this.status.textContent = "";
        } else if (!this.query.valid) {
            this.status.textContent = "Invalid pattern";
        } else {
            this.status.textContent = this.matchCountText();
        }
    }

    // Counting stops at the limit from the environment file, so a common word in a long note can't stall typing.
    matchCountText() {
        const { main } = this.view.state.selection;
        const cursor = this.query.getCursor(this.view.state);
        let count = 0;
        let current = 0;
        while (count < this.matchCountLimit && !cursor.next().done) {
            count++;
            if (cursor.value.from === main.from && cursor.value.to === main.to) {
                current = count;
            }
        }

        if (count === 0) {
            return "No matches";
        }

        const hasMore = count === this.matchCountLimit && !cursor.next().done;
        const total = hasMore ? `${count}+` : String(count);
        if (current > 0) {
            return `${current} of ${total}`;
        }

        return total === "1" ? "1 match" : `${total} matches`;
    }

    focusSearchField() {
        this.searchField.focus();
        this.searchField.select();
    }

    // Tab moves from the find field straight to the replace field, and the close button comes last.
    tabOrder() {
        const replaceControls = this.expanded ? [this.preserveCaseToggle, this.replaceButton, this.replaceAllButton] : [];
        return [
            this.expandButton,
            this.searchField,
            ...(this.expanded ? [this.replaceField] : []),
            this.caseToggle,
            this.wordToggle,
            this.regexToggle,
            this.selectionToggle,
            this.previousButton,
            this.nextButton,
            ...replaceControls,
            this.closeButton,
        ];
    }

    moveFocus(event) {
        const order = this.tabOrder();
        const next = order.indexOf(event.target) + (event.shiftKey ? -1 : 1);
        if (order.includes(event.target) && next >= 0 && next < order.length) {
            event.preventDefault();
            order[next].focus();
        }
    }

    keydown(event) {
        if (runScopeHandlers(this.view, event, "search-panel")) {
            event.preventDefault();
        } else if (event.key === "Tab" && !event.ctrlKey && !event.altKey) {
            this.moveFocus(event);
        } else if (event.key === "Enter" && event.target === this.searchField) {
            event.preventDefault();
            (event.shiftKey ? findPrevious : findNext)(this.view);
        } else if (event.key === "Enter" && event.target === this.replaceField) {
            event.preventDefault();
            this.replace(replaceNext);
        }
    }

    mount() {
        this.focusSearchField();
    }

    update(update) {
        let queryChanged = false;
        for (const transaction of update.transactions) {
            for (const effect of transaction.effects) {
                if (effect.is(setSearchQuery)) {
                    queryChanged = true;
                    if (!effect.value.eq(this.query)) {
                        this.setQuery(effect.value);
                    }
                }

                if (effect.is(showReplace)) {
                    this.setExpanded(effect.value);
                }
            }
        }

        if (queryChanged || update.docChanged || update.selectionSet) {
            this.updateStatus();
        }
    }

    destroy() {
        panels.delete(this.view);
    }
}

const findTheme = EditorView.theme({
    ".cm-panels": {
        color: "var(--text)",
        backgroundColor: "var(--control-background)",
    },
    ".cm-panels-top": {
        borderBottom: "1px solid var(--border)",
    },
    ".bd-find": {
        display: "flex",
        alignItems: "flex-start",
        gap: "0.25rem",
        padding: "0.25rem 0.5rem",
        fontFamily: "'Segoe UI', sans-serif",
        fontSize: "0.9rem",
    },
    ".bd-find-rows": {
        display: "flex",
        flexDirection: "column",
        gap: "0.25rem",
        flex: "1",
        minWidth: "0",
    },
    ".bd-find-row": {
        display: "flex",
        alignItems: "center",
        gap: "0.25rem",
    },
    ".bd-find-row[hidden]": {
        display: "none",
    },
    ".bd-find-field": {
        font: "inherit",
        color: "var(--text)",
        backgroundColor: "var(--background)",
        border: "1px solid var(--border)",
        borderRadius: "3px",
        padding: "0.1rem 0.4rem",
        width: "16rem",
        maxWidth: "100%",
    },
    ".bd-find-button": {
        font: "inherit",
        color: "var(--text)",
        backgroundColor: "transparent",
        border: "1px solid transparent",
        borderRadius: "3px",
        padding: "0.05rem 0.4rem",
        cursor: "pointer",
    },
    ".bd-find-button:hover": {
        backgroundColor: "var(--control-hover)",
    },
    ".bd-find-option[aria-pressed=true]": {
        borderColor: "var(--border)",
        backgroundColor: "var(--control-hover)",
    },
    ".bd-find-whole-word": {
        textDecoration: "underline",
        textUnderlineOffset: "0.15em",
    },
    ".bd-find-status": {
        color: "var(--muted-text)",
        whiteSpace: "nowrap",
    },
    ".cm-searchMatch": {
        backgroundColor: "var(--search-match)",
    },
    ".cm-searchMatch-selected": {
        backgroundColor: "var(--search-match-current)",
    },
    ".bd-search-area": {
        backgroundColor: "var(--search-area)",
    },
});

export function findPanel(labels, dotnet, matchCountLimit) {
    return [
        search({ top: true, createPanel: view => new FindPanel(view, labels, dotnet, matchCountLimit) }),
        selectedBySearch,
        searchArea,
        findTheme,
    ];
}
