// The tab strip's pointer behavior: the mouse wheel scrolls it sideways, the active tab is kept in view, a double
// click on the empty space past the tabs opens a new tab at the end, and tabs are reordered by dragging. Dragging uses pointer events rather than native drag and drop, which doesn't finish
// inside the WebView2 host (see dragMove.js). While dragging, a copy of the tab follows the pointer and a line marks
// where it will land. C# decides where a dropped tab can go; the line follows the same rule (pinned tabs stay first).

const tabSelector = ".tab";

function otherTabs(strip, dragged) {
    return [...strip.querySelectorAll(tabSelector)].filter(tab => tab !== dragged);
}

// The tab's position once it's taken out of the strip: the number of other tabs whose middle is left of the pointer,
// kept among the tabs of its own kind.
function dropIndex(others, dragged, x) {
    const pinnedCount = others.filter(tab => tab.classList.contains("pinned")).length;
    const index = others.filter(tab => {
        const box = tab.getBoundingClientRect();
        return box.left + box.width / 2 < x;
    }).length;
    return dragged.classList.contains("pinned") ? Math.min(index, pinnedCount) : Math.max(index, pinnedCount);
}

// Where on screen the gap for a tab dropped at the index is.
function gapPosition(others, dragged, index) {
    if (others.length === 0) {
        return dragged.getBoundingClientRect().left;
    }

    return index === 0 ? others[0].getBoundingClientRect().left : others[index - 1].getBoundingClientRect().right;
}

function createGhost(tab, startX, startY) {
    const box = tab.getBoundingClientRect();
    const ghost = tab.cloneNode(true);
    ghost.removeAttribute("id");
    ghost.removeAttribute("role");
    ghost.setAttribute("aria-hidden", "true");
    ghost.classList.add("tab-drag-ghost");
    ghost.style.width = `${box.width}px`;
    ghost.style.height = `${box.height}px`;
    document.body.append(ghost);
    return { element: ghost, offsetX: startX - box.left, offsetY: startY - box.top };
}

function moveGhost(ghost, x, y) {
    ghost.element.style.left = `${x - ghost.offsetX}px`;
    ghost.element.style.top = `${y - ghost.offsetY}px`;
}

function showIndicator(indicator, strip, x) {
    const box = strip.getBoundingClientRect();
    const left = Math.min(Math.max(x, box.left), box.right);
    indicator.style.left = `${left}px`;
    indicator.style.top = `${box.top}px`;
    indicator.style.height = `${box.height}px`;
    indicator.classList.add("shown");
}

export function registerTabStrip(strip, indicator, dotnet, dragThreshold = 4) {
    let drag = null;
    let suppressClick = false;

    const wheel = event => {
        if (event.deltaY === 0 || event.deltaX !== 0) {
            return;
        }

        strip.scrollLeft += event.deltaY;
        event.preventDefault();
    };

    const pointerDown = event => {
        const tab = event.target.closest(tabSelector);
        if (event.button !== 0 || !tab || event.target.closest("button")) {
            return;
        }

        drag = { tab, id: tab.dataset.tabId, startX: event.clientX, startY: event.clientY, ghost: null };
    };

    const pointerMove = event => {
        if (!drag) {
            return;
        }

        if (!drag.ghost && Math.abs(event.clientX - drag.startX) < dragThreshold) {
            return;
        }

        if (!drag.ghost) {
            drag.ghost = createGhost(drag.tab, drag.startX, drag.startY);
            drag.tab.classList.add("dragging");
        }

        const others = otherTabs(strip, drag.tab);
        drag.index = dropIndex(others, drag.tab, event.clientX);
        moveGhost(drag.ghost, event.clientX, event.clientY);
        showIndicator(indicator, strip, gapPosition(others, drag.tab, drag.index));
    };

    const endDrag = () => {
        const finished = drag;
        drag = null;
        finished.tab.classList.remove("dragging");
        finished.ghost?.element.remove();
        indicator.classList.remove("shown");
        return finished;
    };

    const pointerUp = () => {
        if (!drag) {
            return;
        }

        const finished = endDrag();
        if (finished.ghost) {
            // The click that follows a drag isn't a choice of tab.
            suppressClick = true;
            dotnet.invokeMethodAsync("MoveTab", finished.id, finished.index);
        }
    };

    const pointerCancel = () => {
        if (drag) {
            endDrag();
        }
    };

    const doubleClick = event => {
        if (event.button === 0 && !event.target.closest(tabSelector)) {
            dotnet.invokeMethodAsync("NewTabAtEnd");
        }
    };

    const click = event => {
        if (suppressClick) {
            suppressClick = false;
            event.stopPropagation();
            event.preventDefault();
        }
    };

    strip.addEventListener("wheel", wheel, { passive: false });
    strip.addEventListener("pointerdown", pointerDown);
    window.addEventListener("pointermove", pointerMove);
    window.addEventListener("pointerup", pointerUp);
    window.addEventListener("pointercancel", pointerCancel);
    strip.addEventListener("click", click, { capture: true });
    strip.addEventListener("dblclick", doubleClick);

    return {
        scrollToActive: () => strip.querySelector(`${tabSelector}.active`)?.scrollIntoView({ block: "nearest", inline: "nearest" }),
        dispose: () => {
            pointerCancel();
            strip.removeEventListener("wheel", wheel);
            strip.removeEventListener("pointerdown", pointerDown);
            window.removeEventListener("pointermove", pointerMove);
            window.removeEventListener("pointerup", pointerUp);
            window.removeEventListener("pointercancel", pointerCancel);
            strip.removeEventListener("click", click, { capture: true });
            strip.removeEventListener("dblclick", doubleClick);
        },
    };
}
