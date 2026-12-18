import { afterEach, describe, expect, it, vi } from "vitest";
import { focusNameBox, registerExplorerPanel, revealRow } from "../../wwwroot/explorer.js";
import { fakeDotnet } from "./helpers.js";

function setUp(options, postFiles) {
    const shell = document.createElement("div");
    const panel = document.createElement("aside");
    panel.innerHTML = `<div class="explorer-tree" tabindex="0" data-folder="C:\\P">`
        + `<div id="explorer-row-0" class="explorer-row selected" data-path="C:\\P\\a.md" data-folder="C:\\P"><span class="explorer-name">a.md</span></div>`
        + `<div id="explorer-row-1" class="explorer-row selected" data-path="C:\\P\\Sub" data-folder="C:\\P\\Sub"><span class="explorer-name">Sub</span></div>`
        + `<div id="explorer-row-2" class="explorer-row" data-path="C:\\P\\b.md" data-folder="C:\\P"><span class="explorer-name">b.md</span></div>`
        + `<input class="explorer-name-box"></div><input class="explorer-search"><div class="explorer-resize"></div>`
        + `<div class="explorer-drag-label"></div>`;
    shell.append(panel);
    document.body.append(shell);
    panel.getBoundingClientRect = () => ({ width: 200 });
    const handle = panel.querySelector(".explorer-resize");
    handle.setPointerCapture = vi.fn();
    const dotnet = fakeDotnet();
    const registration = registerExplorerPanel(panel, handle, dotnet, options, postFiles);
    return { shell, panel, handle, dotnet, registration };
}

function pointer(target, type, clientX, button = 0) {
    const event = new MouseEvent(type, { bubbles: true, cancelable: true, clientX, button });
    event.pointerId = 1;
    target.dispatchEvent(event);
    return event;
}

function key(target, keyName, ctrlKey = false, shiftKey = false) {
    const event = new KeyboardEvent("keydown", { key: keyName, ctrlKey, shiftKey, bubbles: true, cancelable: true });
    target.dispatchEvent(event);
    return event;
}

// jsdom has no DataTransfer, so native drags carry a stand-in.
function transfer(types, files = []) {
    return { types, files, dropEffect: "none" };
}

function dragEvent(target, type, dataTransfer, ctrlKey = false, relatedTarget = null) {
    const event = new Event(type, { bubbles: true, cancelable: true });
    Object.assign(event, { dataTransfer, ctrlKey, relatedTarget });
    target.dispatchEvent(event);
    return event;
}


afterEach(() => {
    vi.unstubAllGlobals();
});

describe("registerExplorerPanel", () => {
    it("resizes the panel while dragging its edge, within its limits, and sends the width when released", () => {
        vi.stubGlobal("innerWidth", 1000);
        const { shell, handle, dotnet } = setUp({ minimumWidth: 150, maximumFraction: 0.5 });

        pointer(handle, "pointerdown", 200);
        expect(handle.setPointerCapture).toHaveBeenCalledWith(1);
        pointer(handle, "pointermove", 260.4);
        expect(shell.style.getPropertyValue("--explorer-width")).toBe("260px");
        pointer(handle, "pointermove", 900);
        expect(shell.style.getPropertyValue("--explorer-width")).toBe("500px");
        pointer(handle, "pointermove", 0);
        pointer(handle, "pointerup", 0);

        expect(dotnet.invokeMethodAsync).toHaveBeenCalledWith("SetWidth", 150);
    });

    it("sends nothing for a click without a drag, another button, or a move without a press", () => {
        const { handle, dotnet } = setUp();

        pointer(handle, "pointermove", 300);
        pointer(handle, "pointerdown", 200, 2);
        pointer(handle, "pointerdown", 200);
        pointer(handle, "pointercancel", 200);
        pointer(handle, "pointerup", 200);

        expect(dotnet.invokeMethodAsync).not.toHaveBeenCalled();
    });

    it("uses the default limits", () => {
        vi.stubGlobal("innerWidth", 1000);
        const { shell, handle } = setUp();

        pointer(handle, "pointerdown", 200);
        pointer(handle, "pointermove", 0);
        expect(shell.style.getPropertyValue("--explorer-width")).toBe("120px");
        pointer(handle, "pointermove", 2000);
        expect(shell.style.getPropertyValue("--explorer-width")).toBe("600px");
    });

    it("keeps the tree's keys from scrolling it or reaching the browser, but leaves other keys and places alone", () => {
        const { panel, registration, handle, dotnet } = setUp();
        const tree = panel.querySelector(".explorer-tree");
        const search = panel.querySelector(".explorer-search");

        expect(key(tree, "ArrowDown").defaultPrevented).toBe(true);
        expect(key(tree, "Enter").defaultPrevented).toBe(true);
        expect(key(tree, " ").defaultPrevented).toBe(true);
        expect(key(tree, "F", true).defaultPrevented).toBe(true);
        expect(key(tree, "Tab").defaultPrevented).toBe(false);
        expect(key(tree, "f").defaultPrevented).toBe(false);
        expect(key(search, "ArrowDown").defaultPrevented).toBe(false);

        registration.dispose();
        expect(key(tree, "ArrowDown").defaultPrevented).toBe(false);
        pointer(handle, "pointerdown", 200);
        pointer(handle, "pointermove", 300);
        pointer(handle, "pointerup", 300);
        expect(dotnet.invokeMethodAsync).not.toHaveBeenCalled();
    });
});

describe("the tree's own keys and dragging", () => {
    const treeKeys = [
        { command: "explorerNewFile", key: "n", control: true, shift: false, alt: false },
        { command: "explorerDeletePermanently", key: "Delete", control: false, shift: true, alt: false },
    ];

    it("keeps the explorer's key bindings from the browser, but not keys typed into the name box", () => {
        const { panel } = setUp({ treeKeys });
        const tree = panel.querySelector(".explorer-tree");

        expect(key(tree, "N", true).defaultPrevented).toBe(true);
        expect(key(tree, "Delete", false, true).defaultPrevented).toBe(true);
        expect(key(tree, "Delete").defaultPrevented).toBe(false);
        expect(key(panel.querySelector(".explorer-name-box"), "ArrowDown").defaultPrevented).toBe(false);
    });

    // jsdom has no layout, so the element under the pointer is stubbed.
    function pointerAt(element, type, x, y, extra = {}) {
        document.elementFromPoint = () => element;
        const event = new MouseEvent(type, { bubbles: true, cancelable: true, clientX: x, clientY: y, button: 0, ...extra });
        (type === "pointerdown" ? element : window).dispatchEvent(event);
        return event;
    }

    it("drags the selection from a selected row onto a folder, moving it, or copying it with Ctrl", () => {
        const { panel, dotnet } = setUp({ dragThreshold: 4 });
        const selected = panel.querySelector("#explorer-row-0");
        const folderRow = panel.querySelector("#explorer-row-1");

        pointerAt(selected, "pointerdown", 10, 10);
        pointerAt(selected, "pointermove", 12, 11);
        expect(selected.classList.contains("dragged")).toBe(false);
        pointerAt(folderRow, "pointermove", 10, 40);
        const label = panel.querySelector(".explorer-drag-label");
        expect(selected.classList.contains("dragged")).toBe(true);
        expect(panel.classList.contains("dragging-items")).toBe(true);
        expect(folderRow.classList.contains("drop-target")).toBe(true);
        expect([label.textContent, label.style.left, label.style.top, label.classList.contains("showing")]).toEqual(["2 items", "24px", "54px", true]);
        pointerAt(folderRow, "pointermove", 10, 42, { ctrlKey: true });
        expect(label.textContent).toBe("+ 2 items");
        pointerAt(folderRow, "pointerup", 10, 40, { ctrlKey: true });
        expect(label.classList.contains("showing")).toBe(false);
        expect(panel.classList.contains("dragging-items")).toBe(false);

        expect(dotnet.invokeMethodAsync).toHaveBeenCalledWith("DropItemsAsync", ["C:\\P\\a.md", "C:\\P\\Sub"], "C:\\P\\Sub", true);
        expect(selected.classList.contains("dragged")).toBe(false);
        expect(folderRow.classList.contains("drop-target")).toBe(false);
        const click = new MouseEvent("click", { bubbles: true, cancelable: true });
        folderRow.dispatchEvent(click);
        expect(click.defaultPrevented).toBe(true);
        const nextClick = new MouseEvent("click", { bubbles: true, cancelable: true });
        folderRow.dispatchEvent(nextClick);
        expect(nextClick.defaultPrevented).toBe(false);
    });

    it("drags just an unselected row, onto a file's folder or the tree's empty space", () => {
        const { panel, dotnet } = setUp();
        const row = panel.querySelector("#explorer-row-2");
        const tree = panel.querySelector(".explorer-tree");

        pointerAt(row, "pointerdown", 10, 60);
        pointerAt(tree, "pointermove", 10, 100);
        expect(tree.classList.contains("drop-target")).toBe(true);
        expect(panel.querySelector(".explorer-drag-label").textContent).toBe("b.md");
        panel.querySelector(".explorer-drag-label").remove();
        pointerAt(tree, "pointermove", 10, 101);
        pointerAt(tree, "pointerup", 10, 100);

        expect(dotnet.invokeMethodAsync).toHaveBeenCalledWith("DropItemsAsync", ["C:\\P\\b.md"], "C:\\P", false);
    });

    it("drops nothing outside the tree, on Esc, for a press that doesn't move, or from a chevron or other button", () => {
        const { panel, dotnet } = setUp();
        const row = panel.querySelector("#explorer-row-2");
        const button = document.createElement("button");
        row.append(button);

        pointerAt(row, "pointerdown", 10, 60);
        pointerAt(document.body, "pointermove", 500, 60);
        pointerAt(document.body, "pointerup", 500, 60);

        pointerAt(row, "pointerdown", 10, 60);
        pointerAt(row, "pointermove", 10, 90);
        window.dispatchEvent(new KeyboardEvent("keydown", { key: "Tab" }));
        const escape = new KeyboardEvent("keydown", { key: "Escape", cancelable: true });
        window.dispatchEvent(escape);
        expect(escape.defaultPrevented).toBe(true);
        expect(row.classList.contains("dragged")).toBe(false);
        pointerAt(row, "pointerup", 10, 90);

        pointerAt(row, "pointerdown", 10, 60);
        pointerAt(row, "pointerup", 10, 60);
        pointerAt(button, "pointerdown", 10, 60);
        pointerAt(row, "pointermove", 10, 90);
        pointerAt(row, "pointerdown", 10, 60, { button: 2 });
        pointerAt(row, "pointermove", 10, 90);
        window.dispatchEvent(new Event("pointercancel"));
        pointerAt(row, "pointermove", 10, 90);

        expect(dotnet.invokeMethodAsync).not.toHaveBeenCalled();
        expect(row.classList.contains("dragged")).toBe(false);
    });

    it("sends files from Windows Explorer to the host with the folder, and ignores other drags", () => {
        const posted = vi.fn();
        const { panel, dotnet } = setUp({}, posted);
        const fileRow = panel.querySelector("#explorer-row-2");
        const files = ["file"];

        const over = transfer(["Files"], files);
        expect(dragEvent(fileRow, "dragover", over).defaultPrevented).toBe(true);
        expect(over.dropEffect).toBe("copy");
        expect(fileRow.classList.contains("drop-target")).toBe(true);
        dragEvent(fileRow, "dragleave", over, false, panel.querySelector("#explorer-row-1"));
        expect(fileRow.classList.contains("drop-target")).toBe(true);
        dragEvent(fileRow, "dragleave", over, false, document.body);
        expect(fileRow.classList.contains("drop-target")).toBe(false);
        dragEvent(fileRow, "drop", transfer(["Files"], files));
        dragEvent(fileRow, "drop", transfer(["Files"], []));
        expect(dragEvent(fileRow, "dragover", transfer(["text/plain"])).defaultPrevented).toBe(false);
        expect(dragEvent(fileRow, "drop", transfer(["text/plain"])).defaultPrevented).toBe(false);
        expect(dragEvent(panel.querySelector(".explorer-search"), "dragover", transfer(["Files"])).defaultPrevented).toBe(false);

        expect(posted).toHaveBeenCalledTimes(1);
        expect(posted).toHaveBeenCalledWith("C:\\P", files);
        expect(dotnet.invokeMethodAsync).not.toHaveBeenCalled();
    });

    it("posts dropped files through WebView2 by default, and stops listening once disposed", () => {
        const postMessageWithAdditionalObjects = vi.fn();
        vi.stubGlobal("chrome", { webview: { postMessageWithAdditionalObjects } });
        const { panel, registration } = setUp();
        const row = panel.querySelector("#explorer-row-2");

        dragEvent(row, "drop", transfer(["Files"], ["file"]));
        registration.dispose();
        dragEvent(row, "drop", transfer(["Files"], ["file"]));

        expect(postMessageWithAdditionalObjects).toHaveBeenCalledTimes(1);
        expect(postMessageWithAdditionalObjects).toHaveBeenCalledWith("explorerFilesDropped:C:\\P", ["file"]);
    });
});

describe("focusNameBox", () => {
    it("focuses the box with the start of the name selected", () => {
        const input = document.createElement("input");
        input.value = "notes.md";
        document.body.append(input);

        focusNameBox(input, 5);
        focusNameBox(null, 1);

        expect(document.activeElement).toBe(input);
        expect([input.selectionStart, input.selectionEnd]).toEqual([0, 5]);
    });
});

describe("revealRow", () => {
    it("scrolls a row into view, if it's there", () => {
        const { panel } = setUp();
        const tree = panel.querySelector(".explorer-tree");
        const row = tree.querySelector("#explorer-row-0");
        row.scrollIntoView = vi.fn();

        revealRow(tree, "explorer-row-0");
        revealRow(tree, "explorer-row-9");
        revealRow(null, "explorer-row-0");

        expect(row.scrollIntoView).toHaveBeenCalledTimes(1);
        expect(row.scrollIntoView).toHaveBeenCalledWith({ block: "nearest" });
    });
});
