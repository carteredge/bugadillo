// Pointer behavior for tab strips and the group area. Dragging uses pointer events rather than native drag and drop,
// which doesn't finish inside the WebView2 host (see dragMove.js). C# decides what a drop does; the marks shown while
// dragging follow the same rules (pinned tabs stay first, a group's only tab can't split its own group).

const tabSelector = ".tab";
const stripSelector = ".tab-strip[data-group-id]";
const frameSelector = ".group-frame[data-group-id]";
const dividerSelector = ".group-divider[data-split-id]";
const paneSelector = ".document-pane[data-tab-id]";

const inside = (box, x, y) => x >= box.left && x < box.right && y >= box.top && y < box.bottom;

const middleButton = 1;

// One strip: the mouse wheel scrolls it sideways, the active tab is kept in view, a double click on the empty space
// past the tabs opens a new tab at the end, and a middle click closes an unpinned tab.
export function registerTabStrip(strip, dotnet) {
    const wheel = event => {
        if (event.deltaY === 0 || event.deltaX !== 0) {
            return;
        }

        strip.scrollLeft += event.deltaY;
        event.preventDefault();
    };

    const doubleClick = event => {
        if (event.button === 0 && !event.target.closest(tabSelector)) {
            dotnet.invokeMethodAsync("NewTabAtEnd");
        }
    };

    // Pressing the middle button would otherwise start the browser's scrolling mode.
    const middleDown = event => {
        if (event.button === middleButton) {
            event.preventDefault();
        }
    };

    const middleClick = event => {
        const tab = event.target.closest(tabSelector);
        if (event.button === middleButton && tab && !tab.classList.contains("pinned")) {
            dotnet.invokeMethodAsync("CloseTab", tab.dataset.tabId);
        }
    };

    strip.addEventListener("wheel", wheel, { passive: false });
    strip.addEventListener("dblclick", doubleClick);
    strip.addEventListener("mousedown", middleDown);
    strip.addEventListener("auxclick", middleClick);

    return {
        scrollToActive: () => strip.querySelector(`${tabSelector}.active`)?.scrollIntoView({ block: "nearest", inline: "nearest" }),
        dispose: () => {
            strip.removeEventListener("wheel", wheel);
            strip.removeEventListener("dblclick", doubleClick);
            strip.removeEventListener("mousedown", middleDown);
            strip.removeEventListener("auxclick", middleClick);
        },
    };
}

// The tab's position in a strip once it's taken out: the number of other tabs whose middle is left of the pointer,
// kept among the tabs of its own kind.
function dropIndex(others, dragged, x) {
    const pinnedCount = others.filter(tab => tab.classList.contains("pinned")).length;
    const index = others.filter(tab => {
        const box = tab.getBoundingClientRect();
        return box.left + box.width / 2 < x;
    }).length;
    return dragged.classList.contains("pinned") ? Math.min(index, pinnedCount) : Math.max(index, pinnedCount);
}

// Where on screen the gap for a tab dropped at the index is; an empty strip's gap is at its start.
function gapPosition(others, index, strip) {
    if (others.length === 0) {
        return strip.getBoundingClientRect().left;
    }

    return index === 0 ? others[0].getBoundingClientRect().left : others[index - 1].getBoundingClientRect().right;
}

// The side of a box the point is near, or null in the middle.
function edgeOf(box, x, y, edgeFraction) {
    const distances = [
        ["Left", (x - box.left) / box.width],
        ["Right", (box.right - x) / box.width],
        ["Up", (y - box.top) / box.height],
        ["Down", (box.bottom - y) / box.height],
    ];
    const [side, distance] = distances.reduce((nearest, entry) => (entry[1] < nearest[1] ? entry : nearest));
    return distance < edgeFraction ? side : null;
}

// The half of a box on one side.
function halfOf(box, side) {
    switch (side) {
        case "Left":
            return { left: box.left, top: box.top, width: box.width / 2, height: box.height };
        case "Right":
            return { left: box.left + box.width / 2, top: box.top, width: box.width / 2, height: box.height };
        case "Up":
            return { left: box.left, top: box.top, width: box.width, height: box.height / 2 };
        default:
            return { left: box.left, top: box.top + box.height / 2, width: box.width, height: box.height / 2 };
    }
}

// What dropping the tab here would do: go into a strip at a position, into a group (at the end of its strip), or
// into a new group split off one side of a group. Null where a drop does nothing.
function dropTarget(area, drag, x, y, edgeFraction) {
    for (const strip of area.querySelectorAll(stripSelector)) {
        if (inside(strip.getBoundingClientRect(), x, y)) {
            const others = [...strip.querySelectorAll(tabSelector)].filter(tab => tab !== drag.tab);
            const index = dropIndex(others, drag.tab, x);
            return { kind: "strip", groupId: strip.dataset.groupId, index, line: gapPosition(others, index, strip), strip };
        }
    }

    for (const frame of area.querySelectorAll(frameSelector)) {
        const box = frame.getBoundingClientRect();
        if (!inside(box, x, y)) {
            continue;
        }

        const isOwnGroup = frame.dataset.groupId === drag.groupId;
        const side = edgeOf(box, x, y, edgeFraction);
        if (side === null) {
            return isOwnGroup ? null : { kind: "group", groupId: frame.dataset.groupId, shade: box };
        }

        const isOnlyTab = isOwnGroup && Number(frame.dataset.tabCount) === 1;
        return isOnlyTab ? null : { kind: "split", groupId: frame.dataset.groupId, side, shade: halfOf(box, side) };
    }

    return null;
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

function place(element, box) {
    element.style.left = `${box.left}px`;
    element.style.top = `${box.top}px`;
    element.style.width = `${box.width}px`;
    element.style.height = `${box.height}px`;
    element.classList.add("shown");
}

function showTarget(target, indicator, shade) {
    indicator.classList.remove("shown");
    shade.classList.remove("shown");
    if (target?.kind === "strip") {
        const box = target.strip.getBoundingClientRect();
        const left = Math.min(Math.max(target.line, box.left), box.right);
        place(indicator, { left, top: box.top, width: 2, height: box.height });
    } else if (target) {
        place(shade, target.shade);
    }
}

function drop(dotnet, tabId, target) {
    if (target?.kind === "split") {
        dotnet.invokeMethodAsync("SplitTab", tabId, target.groupId, target.side);
    } else if (target) {
        dotnet.invokeMethodAsync("MoveTab", tabId, target.groupId, target.kind === "strip" ? target.index : -1);
    }
}

// The whole group area: dragging tabs within and between strips and onto groups, dragging the dividers between
// groups, and activating the tab whose pane focus moves into. Divider moves are sent at most once a frame. Options: dragThreshold and minimumGroupSize in pixels,
// edgeFraction (how near a group's edge a drop splits it).
export function registerGroupArea(area, indicator, shade, dotnet, options) {
    const { dragThreshold = 4, minimumGroupSize = 120, edgeFraction = 0.25 } = options ?? {};
    let drag = null;
    let divider = null;
    let suppressClick = false;

    const startTabDrag = (event, tab) => {
        drag = {
            tab,
            id: tab.dataset.tabId,
            groupId: tab.closest(stripSelector)?.dataset.groupId,
            startX: event.clientX,
            startY: event.clientY,
            ghost: null,
            target: null,
        };
    };

    const startDividerDrag = (event, element) => {
        event.preventDefault();
        element.setPointerCapture(event.pointerId);
        divider = { splitId: element.dataset.splitId, index: Number(element.dataset.index), isRow: element.dataset.orientation === "Row", frame: 0, latest: null };
    };

    const pointerDown = event => {
        if (event.button !== 0) {
            return;
        }

        const dividerElement = event.target.closest(dividerSelector);
        if (dividerElement) {
            startDividerDrag(event, dividerElement);
            return;
        }

        const tab = event.target.closest(tabSelector);
        if (tab && !event.target.closest("button")) {
            startTabDrag(event, tab);
        }
    };

    const moveDivider = event => {
        const box = area.getBoundingClientRect();
        const [offset, extent] = divider.isRow ? [event.clientX - box.left, box.width] : [event.clientY - box.top, box.height];
        if (extent <= 0) {
            return;
        }

        divider.latest = [offset / extent, minimumGroupSize / extent];
        if (divider.frame) {
            return;
        }

        divider.frame = requestAnimationFrame(() => {
            if (!divider) {
                return;
            }

            divider.frame = 0;
            dotnet.invokeMethodAsync("MoveDivider", divider.splitId, divider.index, ...divider.latest);
        });
    };

    const moveTab = event => {
        if (!drag.ghost && Math.hypot(event.clientX - drag.startX, event.clientY - drag.startY) < dragThreshold) {
            return;
        }

        if (!drag.ghost) {
            drag.ghost = createGhost(drag.tab, drag.startX, drag.startY);
            drag.tab.classList.add("dragging");
        }

        moveGhost(drag.ghost, event.clientX, event.clientY);
        drag.target = dropTarget(area, drag, event.clientX, event.clientY, edgeFraction);
        showTarget(drag.target, indicator, shade);
    };

    const pointerMove = event => {
        if (divider) {
            moveDivider(event);
        } else if (drag) {
            moveTab(event);
        }
    };

    const endDrag = () => {
        const finished = drag;
        drag = null;
        finished.tab.classList.remove("dragging");
        finished.ghost?.element.remove();
        showTarget(null, indicator, shade);
        return finished;
    };

    const endDividerDrag = () => {
        if (divider.frame) {
            cancelAnimationFrame(divider.frame);
        }

        const finished = divider;
        divider = null;
        return finished;
    };

    const pointerUp = () => {
        if (divider) {
            const finished = endDividerDrag();
            if (finished.latest) {
                dotnet.invokeMethodAsync("MoveDivider", finished.splitId, finished.index, ...finished.latest);
            }

            return;
        }

        if (!drag) {
            return;
        }

        const finished = endDrag();
        if (finished.ghost) {
            // The click that follows a drag isn't a choice of tab.
            suppressClick = true;
            drop(dotnet, finished.id, finished.target);
        }
    };

    const pointerCancel = () => {
        if (divider) {
            endDividerDrag();
        }

        if (drag) {
            endDrag();
        }
    };

    const click = event => {
        if (suppressClick) {
            suppressClick = false;
            event.stopPropagation();
            event.preventDefault();
        }
    };

    // Focus coming back from outside the page, as when a native file dialog closes, has no relatedTarget. It returns
    // to the pane that last had it, which may no longer be the active tab, so it doesn't activate anything.
    const focusIn = event => {
        const pane = event.target.closest(paneSelector);
        if (pane && event.relatedTarget && !pane.contains(event.relatedTarget)) {
            dotnet.invokeMethodAsync("ActivatePane", pane.dataset.tabId);
        }
    };

    area.addEventListener("pointerdown", pointerDown);
    area.addEventListener("focusin", focusIn);
    window.addEventListener("pointermove", pointerMove);
    window.addEventListener("pointerup", pointerUp);
    window.addEventListener("pointercancel", pointerCancel);
    area.addEventListener("click", click, { capture: true });

    return {
        dispose: () => {
            pointerCancel();
            area.removeEventListener("pointerdown", pointerDown);
            area.removeEventListener("focusin", focusIn);
            window.removeEventListener("pointermove", pointerMove);
            window.removeEventListener("pointerup", pointerUp);
            window.removeEventListener("pointercancel", pointerCancel);
            area.removeEventListener("click", click, { capture: true });
        },
    };
}
