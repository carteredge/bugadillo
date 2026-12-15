import { syntaxTree } from "@codemirror/language";
import { StateEffect, StateField } from "@codemirror/state";
import { Decoration, EditorView } from "@codemirror/view";

// Ctrl + click follows a link, as in VS Code and Word; a plain click places the cursor. While Ctrl is held, the
// link under the pointer is underlined and shows a hand cursor. The link's target goes to .NET, which decides how
// it opens (LinkFollower). Footnote references look like links to the parser, so they're left alone.
// Links in the preview are followed by preview.js instead.

const setHoveredLink = StateEffect.define();
const followableMark = Decoration.mark({ class: "bd-followable-link" });

const hoveredLink = StateField.define({
    create: () => null,
    update(range, transaction) {
        for (const effect of transaction.effects) {
            if (effect.is(setHoveredLink)) {
                return effect.value;
            }
        }

        return transaction.docChanged ? null : range;
    },
    provide: field => EditorView.decorations.from(field, range =>
        range === null ? Decoration.none : Decoration.set([followableMark.range(range.from, range.to)])),
});

const linkNodes = new Set(["Link", "Image", "Autolink", "LinkReference"]);

function normalizeLabel(label) {
    return label.trim().replace(/\s+/g, " ").toLowerCase();
}

function childText(state, node, name) {
    const child = node.getChild(name);
    return child ? state.sliceDoc(child.from, child.to) : null;
}

function definitionFor(state, label) {
    let url = null;
    syntaxTree(state).iterate({
        enter(node) {
            if (url !== null) {
                return false;
            }

            if (node.name === "LinkReference") {
                const definitionLabel = childText(state, node.node, "LinkLabel");
                if (definitionLabel && normalizeLabel(definitionLabel.slice(1, -1)) === label) {
                    url = childText(state, node.node, "URL");
                }

                return false;
            }

            return undefined;
        },
    });
    return url;
}

// [text][label] names its label; [label] and [label][] use the text itself.
function referenceLabel(state, node) {
    const label = childText(state, node, "LinkLabel");
    if (label && label.length > 2) {
        return label.slice(1, -1);
    }

    const marks = node.getChildren("LinkMark");
    return marks.length >= 2 ? state.sliceDoc(marks[0].to, marks[1].from) : null;
}

// <name@example.com> is an email autolink, written without its mailto: scheme.
function withMailScheme(url) {
    return !url.includes(":") && url.includes("@") ? `mailto:${url}` : url;
}

function targetOf(state, node) {
    if (node.name === "LinkReference" && childText(state, node, "LinkLabel")?.startsWith("[^")) {
        return null;
    }

    const url = childText(state, node, "URL");
    if (node.name === "Autolink") {
        return url && withMailScheme(url);
    }

    if (url !== null) {
        return url;
    }

    const label = referenceLabel(state, node);
    return label === null || label.startsWith("^") ? null : definitionFor(state, normalizeLabel(label));
}

export function linkAt(state, position) {
    for (const side of [1, -1]) {
        for (let node = syntaxTree(state).resolveInner(position, side); node; node = node.parent) {
            if (linkNodes.has(node.name)) {
                const url = targetOf(state, node);
                if (url) {
                    return { from: node.from, to: node.to, url };
                }
            }
        }
    }

    return null;
}

// Positions at a link's edges count only if the pointer is over the link itself, not past the end of its line.
export function linkUnder(view, event) {
    const position = view.posAtCoords({ x: event.clientX, y: event.clientY });
    const link = position === null ? null : linkAt(view.state, position);
    if (!link) {
        return null;
    }

    if (position === link.to && event.clientX > (view.coordsAtPos(position, -1)?.right ?? -Infinity)) {
        return null;
    }

    return link;
}

function showHover(view, link) {
    const current = view.state.field(hoveredLink);
    if (current?.from !== link?.from || current?.to !== link?.to) {
        view.dispatch({ effects: setHoveredLink.of(link && { from: link.from, to: link.to }) });
    }
}

const followableTheme = EditorView.theme({
    ".bd-followable-link": {
        textDecoration: "underline",
        cursor: "pointer",
    },
});

export function linkFollowing(follow) {
    let lastPointer = null;

    return [
        hoveredLink,
        followableTheme,
        EditorView.domEventHandlers({
            mousedown(event, view) {
                if (event.button !== 0 || !event.ctrlKey || event.shiftKey || event.altKey) {
                    return false;
                }

                const link = linkUnder(view, event);
                if (!link) {
                    return false;
                }

                event.preventDefault();
                showHover(view, null);
                follow(link.url);
                return true;
            },
            mousemove(event, view) {
                lastPointer = event;
                showHover(view, event.ctrlKey ? linkUnder(view, event) : null);
                return false;
            },
            mouseleave(_event, view) {
                lastPointer = null;
                showHover(view, null);
                return false;
            },
            keydown(event, view) {
                if (event.key === "Control" && lastPointer) {
                    showHover(view, linkUnder(view, lastPointer));
                }

                return false;
            },
            keyup(event, view) {
                if (event.key === "Control") {
                    showHover(view, null);
                }

                return false;
            },
        }),
    ];
}
