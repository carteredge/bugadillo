import { describe, expect, it, vi } from "vitest";
import { fileDrop } from "../src/fileDrop.js";
import { createView } from "./helpers.js";

function dragEvent(type, files, types = files?.length ? ["Files"] : [], data = {}) {
    const event = new Event(type, { bubbles: true, cancelable: true });
    const dataTransfer = files === undefined ? undefined : { files, types, getData: format => data[format] ?? "" };
    Object.assign(event, { clientX: 0, clientY: 0, dataTransfer });
    return event;
}

const settle = () => new Promise(resolve => setTimeout(resolve, 0));

describe("fileDrop", () => {
    it("posts dropped files and inserts the answer at the drop point", () => {
        const post = vi.fn();
        const drop = fileDrop(post);
        const view = createView("hello world", [drop.extension]);
        view.posAtCoords = () => 5;
        const files = [{ name: "a.txt" }];

        const dragover = dragEvent("dragover", [], ["Files"]);
        view.contentDOM.dispatchEvent(dragover);
        const event = dragEvent("drop", files);
        view.contentDOM.dispatchEvent(event);

        expect(dragover.defaultPrevented).toBe(true);
        expect(event.defaultPrevented).toBe(true);
        expect(post).toHaveBeenCalledWith(files);

        expect(drop.insertAtDrop(view, " [a.txt](a.txt)")).toBe(true);
        expect(view.state.doc.toString()).toBe("hello [a.txt](a.txt) world");
        expect(view.state.selection.main.head).toBe(20);
    });

    it("leaves drags without files to CodeMirror", () => {
        const post = vi.fn();
        const view = createView("text", [fileDrop(post).extension]);

        const dragover = dragEvent("dragover", []);
        view.contentDOM.dispatchEvent(dragover);
        const textDragover = dragEvent("dragover", undefined);
        view.contentDOM.dispatchEvent(textDragover);
        view.contentDOM.dispatchEvent(dragEvent("drop", undefined));

        expect(dragover.defaultPrevented).toBe(false);
        expect(textDragover.defaultPrevented).toBe(false);
        expect(post).not.toHaveBeenCalled();
    });

    it("uses the cursor when the drop point is unknown, within the current text", () => {
        const drop = fileDrop(vi.fn());
        const view = createView("abc", [drop.extension], { anchor: 1 });
        view.posAtCoords = () => null;

        view.contentDOM.dispatchEvent(dragEvent("drop", [{}]));
        view.dispatch({ changes: { from: 0, to: 3, insert: "" } });
        drop.insertAtDrop(view, "x");

        expect(view.state.doc.toString()).toBe("x");
    });

    it("inserts at the cursor when nothing was dropped yet, and posts to WebView2 by default", () => {
        const drop = fileDrop();
        const view = createView("ab", [drop.extension], { anchor: 1 });
        drop.insertAtDrop(view, "-");
        expect(view.state.doc.toString()).toBe("a-b");

        const postMessageWithAdditionalObjects = vi.fn();
        window.chrome = { webview: { postMessageWithAdditionalObjects } };
        view.contentDOM.dispatchEvent(dragEvent("drop", [{}]));
        delete window.chrome;
        view.contentDOM.dispatchEvent(dragEvent("drop", [{}]));

        expect(postMessageWithAdditionalObjects).toHaveBeenCalledWith("filesDropped", [{}]);
    });

    it("turns a browser's link drag into a web link instead of posting its temporary file", async () => {
        const post = vi.fn();
        const linkWebAddress = vi.fn(async () => "[Example](https://example.com/)");
        const view = createView("ab", [fileDrop(post, linkWebAddress).extension]);
        view.posAtCoords = () => 1;

        const event = dragEvent("drop", [{ name: "Example.url" }], ["Files", "text/uri-list"], {
            "text/uri-list": "# comment\r\n https://example.com/ \r\nhttps://other.example/",
            "text/plain": "https://example.com/",
        });
        view.contentDOM.dispatchEvent(event);
        await settle();

        expect(event.defaultPrevented).toBe(true);
        expect(post).not.toHaveBeenCalled();
        expect(linkWebAddress).toHaveBeenCalledWith("https://example.com/", "Example.url", null);
        expect(view.state.doc.toString()).toBe("a[Example](https://example.com/)b");
    });

    it("passes the dragged link's text, or an image's alt text, from the drag's HTML", async () => {
        const linkWebAddress = vi.fn(async () => "");
        const view = createView("", [fileDrop(vi.fn(), linkWebAddress).extension]);
        const drop = html => dragEvent("drop", [], [], { "text/uri-list": "https://example.com/", "text/html": html });

        view.contentDOM.dispatchEvent(drop('<a href="https://example.com/">\n  Example\n  link </a><img src="x.png" onerror="window.ran = true">'));
        view.contentDOM.dispatchEvent(drop('<a href="https://example.com/"><img src="p.png" alt="A photo"></a>'));
        view.contentDOM.dispatchEvent(drop('<img src="p.png">'));
        await settle();

        expect(linkWebAddress.mock.calls.map(call => call[2])).toEqual(["Example link", "A photo", null]);
        expect(window.ran).toBeUndefined();
    });

    it("drops the plain text when .NET declines the address, or the address without any", async () => {
        const view = createView("", [fileDrop(vi.fn()).extension]);
        view.posAtCoords = () => 0;

        view.contentDOM.dispatchEvent(dragEvent("drop", [], [], { "text/uri-list": "ms-settings:display", "text/plain": "Display" }));
        await settle();
        view.contentDOM.dispatchEvent(dragEvent("drop", [], [], { "text/uri-list": "ms-settings:sound" }));
        await settle();

        expect(view.state.doc.toString()).toBe("ms-settings:soundDisplay");
    });

    it("posts files whose address is local, and leaves app pages to CodeMirror", () => {
        const post = vi.fn();
        const linkWebAddress = vi.fn();
        const view = createView("", [fileDrop(post, linkWebAddress).extension]);
        const files = [{ name: "a.txt" }];

        view.contentDOM.dispatchEvent(dragEvent("drop", files, ["Files"], { "text/uri-list": "file:///C:/a.txt" }));
        const appPage = dragEvent("drop", [], [], { "text/uri-list": `${window.location.origin}/other.md` });
        view.contentDOM.dispatchEvent(appPage);

        expect(post).toHaveBeenCalledWith(files);
        expect(linkWebAddress).not.toHaveBeenCalled();
        expect(appPage.defaultPrevented).toBe(false);
    });
});
