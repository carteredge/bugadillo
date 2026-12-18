// Keys the tree handles itself (in .NET) don't also scroll it or open the browser's find bar.
const navigationKeys = new Set(["ArrowUp", "ArrowDown", "ArrowLeft", "ArrowRight", "Home", "End", "Enter", " "]);

const explorerDropPrefix = "explorerFilesDropped:";
const labelOffset = 14;
const rowSelector = ".explorer-row[data-path]";

const matchesBinding = (binding, event) => event.key.toLowerCase() === binding.key.toLowerCase()
    && event.ctrlKey === binding.control && event.shiftKey === binding.shift && event.altKey === binding.alt;

function defaultPost(folder, files) {
    window.chrome?.webview?.postMessageWithAdditionalObjects(explorerDropPrefix + folder, files);
}

// The project explorer panel. Dragging its edge resizes it: the width is shown at once through the window's
// --explorer-width property and sent to .NET when the drag ends, which keeps it. Options: minimumWidth in pixels,
// maximumFraction of the window's width, treeKeys (the explorer's own key bindings, such as Ctrl + N), and
// dragThreshold, how far the pointer moves before a row drag starts.
//
// Rows can be dragged onto folders (or onto a file, meaning its folder, or empty space, meaning the project's top
// folder): .NET moves them, or copies them with Ctrl held when released; Esc cancels. Native drag and drop doesn't
// finish inside the WebView2 host, so this drag uses pointer events, as tab dragging does (tabs.js). Files from
// Windows Explorer do arrive as a native drop, and are copied in: their paths go to the host, as the editor's dropped
// files do. postFiles stands in for WebView2 in tests.
export function registerExplorerPanel(panel, handle, dotnet, options, postFiles = defaultPost) {
    const { minimumWidth = 120, maximumFraction = 0.6, treeKeys = [], dragThreshold = 4 } = options ?? {};
    let drag = null;
    let rowDrag = null;
    let dropTarget = null;
    let suppressClick = false;

    const clamp = width => Math.round(Math.max(minimumWidth, Math.min(width, window.innerWidth * maximumFraction)));

    const pointerDown = event => {
        if (event.button !== 0) {
            return;
        }

        event.preventDefault();
        handle.setPointerCapture(event.pointerId);
        drag = { startX: event.clientX, startWidth: panel.getBoundingClientRect().width, width: null };
    };

    const pointerMove = event => {
        if (!drag) {
            return;
        }

        drag.width = clamp(drag.startWidth + event.clientX - drag.startX);
        panel.parentElement?.style.setProperty("--explorer-width", `${drag.width}px`);
    };

    const pointerUp = () => {
        const finished = drag;
        drag = null;
        if (finished?.width !== null && finished?.width !== undefined) {
            dotnet.invokeMethodAsync("SetWidth", finished.width);
        }
    };

    // Keys typed into the name box or the search box are left to them.
    const keydown = event => {
        if (event.target.tagName === "INPUT" || !event.target.closest?.(".explorer-tree")) {
            return;
        }

        const isTreeKey = navigationKeys.has(event.key)
            || (event.ctrlKey && event.key.toLowerCase() === "f")
            || treeKeys.some(binding => matchesBinding(binding, event));
        if (isTreeKey) {
            event.preventDefault();
        }
    };

    const folderAt = target => target.closest?.("[data-folder]")?.dataset.folder ?? null;

    const showTarget = element => {
        if (dropTarget !== element) {
            dropTarget?.classList.remove("drop-target");
            element?.classList.add("drop-target");
            dropTarget = element;
        }
    };

    const targetAt = (x, y) => {
        const element = document.elementFromPoint(x, y);
        return element && panel.contains(element) && folderAt(element) !== null
            ? element.closest(rowSelector) ?? element.closest(".explorer-tree")
            : null;
    };

    // A row pressed on (not its chevron or a name box) may start a drag once the pointer moves far enough. A row that's
    // selected takes the whole selection along.
    const rowPointerDown = event => {
        const row = event.target.closest?.(rowSelector);
        if (event.button !== 0 || !row || event.target.closest("button, input")) {
            return;
        }

        rowDrag = { row, startX: event.clientX, startY: event.clientY, rows: null };
    };

    // The label beside the pointer names what's dragged, with a + while Ctrl is held, since releasing then copies.
    const showLabel = (event, rows) => {
        const label = panel.querySelector(".explorer-drag-label");
        if (!label) {
            return;
        }

        const what = rows.length === 1 ? rows[0].querySelector(".explorer-name")?.textContent ?? "" : `${rows.length} items`;
        label.textContent = event.ctrlKey ? `+ ${what}` : what;
        label.style.left = `${event.clientX + labelOffset}px`;
        label.style.top = `${event.clientY + labelOffset}px`;
        label.classList.add("showing");
    };

    const rowPointerMove = event => {
        if (!rowDrag) {
            return;
        }

        if (!rowDrag.rows) {
            if (Math.hypot(event.clientX - rowDrag.startX, event.clientY - rowDrag.startY) < dragThreshold) {
                return;
            }

            rowDrag.rows = rowDrag.row.classList.contains("selected") ? [...panel.querySelectorAll(`${rowSelector}.selected`)] : [rowDrag.row];
            rowDrag.rows.forEach(row => row.classList.add("dragged"));
            panel.classList.add("dragging-items");
        }

        showLabel(event, rowDrag.rows);
        showTarget(targetAt(event.clientX, event.clientY));
    };

    const endRowDrag = () => {
        const finished = rowDrag;
        rowDrag = null;
        finished?.rows?.forEach(row => row.classList.remove("dragged"));
        panel.classList.remove("dragging-items");
        panel.querySelector(".explorer-drag-label")?.classList.remove("showing");
        showTarget(null);
        return finished;
    };

    const rowPointerUp = event => {
        const target = rowDrag?.rows ? targetAt(event.clientX, event.clientY) : null;
        const folder = target ? folderAt(target) : null;
        const finished = endRowDrag();
        if (!finished?.rows) {
            return;
        }

        // The click that follows a drag isn't a choice of row.
        suppressClick = true;
        if (folder !== null) {
            dotnet.invokeMethodAsync("DropItemsAsync", finished.rows.map(row => row.dataset.path), folder, event.ctrlKey);
        }
    };

    const escape = event => {
        if (event.key === "Escape" && rowDrag?.rows) {
            event.preventDefault();
            event.stopPropagation();
            endRowDrag();
            suppressClick = true;
        }
    };

    const click = event => {
        if (suppressClick) {
            suppressClick = false;
            event.stopPropagation();
            event.preventDefault();
        }
    };

    // Native drags: only files, from outside the page.
    const carriesFiles = event => event.dataTransfer?.types?.includes("Files");

    const dragOver = event => {
        if (!carriesFiles(event) || folderAt(event.target) === null) {
            return;
        }

        event.preventDefault();
        event.dataTransfer.dropEffect = "copy";
        showTarget(event.target.closest(rowSelector) ?? event.target.closest(".explorer-tree"));
    };

    const dragLeave = event => {
        if (!panel.contains(event.relatedTarget)) {
            showTarget(null);
        }
    };

    const drop = event => {
        const folder = folderAt(event.target);
        showTarget(null);
        if (!carriesFiles(event) || folder === null) {
            return;
        }

        event.preventDefault();
        event.stopPropagation();
        if (event.dataTransfer.files.length > 0) {
            postFiles(folder, event.dataTransfer.files);
        }
    };

    handle.addEventListener("pointerdown", pointerDown);
    handle.addEventListener("pointermove", pointerMove);
    handle.addEventListener("pointerup", pointerUp);
    handle.addEventListener("pointercancel", pointerUp);
    panel.addEventListener("keydown", keydown);
    panel.addEventListener("pointerdown", rowPointerDown);
    window.addEventListener("pointermove", rowPointerMove);
    window.addEventListener("pointerup", rowPointerUp);
    window.addEventListener("pointercancel", endRowDrag);
    window.addEventListener("keydown", escape, { capture: true });
    panel.addEventListener("click", click, { capture: true });
    panel.addEventListener("dragover", dragOver);
    panel.addEventListener("dragleave", dragLeave);
    panel.addEventListener("drop", drop);
    return {
        dispose: () => {
            panel.removeEventListener("keydown", keydown);
            panel.removeEventListener("pointerdown", rowPointerDown);
            window.removeEventListener("pointermove", rowPointerMove);
            window.removeEventListener("pointerup", rowPointerUp);
            window.removeEventListener("pointercancel", endRowDrag);
            window.removeEventListener("keydown", escape, { capture: true });
            panel.removeEventListener("click", click, { capture: true });
            panel.removeEventListener("dragover", dragOver);
            panel.removeEventListener("dragleave", dragLeave);
            panel.removeEventListener("drop", drop);
            handle.removeEventListener("pointerdown", pointerDown);
            handle.removeEventListener("pointermove", pointerMove);
            handle.removeEventListener("pointerup", pointerUp);
            handle.removeEventListener("pointercancel", pointerUp);
        },
    };
}

// Focuses the name box with the first characters selected (a file's name up to its extension).
export function focusNameBox(input, selectedLength) {
    input?.focus();
    input?.setSelectionRange(0, selectedLength);
}

// Scrolls the tree just enough to show a row, as after moving the selection with the keyboard.
export function revealRow(tree, id) {
    tree?.querySelector(`[id="${CSS.escape(id)}"]`)?.scrollIntoView({ block: "nearest" });
}
