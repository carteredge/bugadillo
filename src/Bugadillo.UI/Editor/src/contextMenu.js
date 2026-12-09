import { ViewPlugin } from "@codemirror/view";

// How long after the Menu key or Shift + F10 the browser's own contextmenu event is taken to come from that key.
const keyboardEventWindowMilliseconds = 500;

function isContextMenuKey(event) {
    return event.key === "ContextMenu" || (event.key === "F10" && event.shiftKey && !event.ctrlKey && !event.altKey && !event.metaKey);
}

// A right-click outside the selection moves the cursor there first, as in Windows text boxes.
function moveCursorToPointer(view, event) {
    const position = view.posAtCoords({ x: event.clientX, y: event.clientY });
    const { from, to } = view.state.selection.main;
    if (position !== null && (position < from || position > to)) {
        view.dispatch({ selection: { anchor: position } });
    }
}

// The editor's own right-click menu, drawn by C#, replaces the browser's. It opens at the pointer, or at the
// cursor from the Menu key or Shift + F10. The find panel keeps the browser's menu for its text boxes.
export function contextMenu(dotnet) {
    return ViewPlugin.fromClass(class {
        constructor(view) {
            this.view = view;
            this.keyboardOpenedAt = -Infinity;
            this.onContextMenu = event => this.contextMenu(event);
            this.onKeydown = event => this.keydown(event);
            view.dom.addEventListener("contextmenu", this.onContextMenu);
            view.dom.addEventListener("keydown", this.onKeydown);
        }

        inEditingArea(event) {
            return this.view.scrollDOM.contains(event.target);
        }

        keydown(event) {
            if (!isContextMenuKey(event) || !this.inEditingArea(event)) {
                return;
            }

            event.preventDefault();
            this.keyboardOpenedAt = event.timeStamp;
            const caret = this.view.coordsAtPos(this.view.state.selection.main.head) ?? this.view.contentDOM.getBoundingClientRect();
            dotnet.invokeMethodAsync("OpenContextMenu", caret.left, caret.bottom, true);
        }

        contextMenu(event) {
            if (!this.inEditingArea(event)) {
                return;
            }

            event.preventDefault();
            if (event.timeStamp - this.keyboardOpenedAt < keyboardEventWindowMilliseconds) {
                return;
            }

            moveCursorToPointer(this.view, event);
            dotnet.invokeMethodAsync("OpenContextMenu", event.clientX, event.clientY, false);
        }

        destroy() {
            this.view.dom.removeEventListener("contextmenu", this.onContextMenu);
            this.view.dom.removeEventListener("keydown", this.onKeydown);
        }
    });
}
