import { EditorView } from "@codemirror/view";

// Files dropped onto the editor. The page can't see their paths, so the files go to the host through WebView2's
// postMessageWithAdditionalObjects, and .NET answers with the links to insert at the drop point. Without this,
// CodeMirror would insert the files' contents.
//
// A link or image dragged from a browser can also carry a temporary file (a shortcut or a copy of the image),
// so the drag's address is checked first and .NET turns it into a web link instead. When .NET declines the
// address, its plain text is inserted, as a text drop would.
export function fileDrop(post = defaultPost, linkWebAddress = async () => null) {
    let dropPosition = null;

    const hasFiles = event => (event.dataTransfer?.files?.length ?? 0) > 0;
    // The browser keeps the file list empty until the drop; only the drag's types show files are coming.
    const carriesFiles = event => event.dataTransfer?.types?.includes("Files") ?? false;

    const extension = EditorView.domEventHandlers({
        dragover(event) {
            if (!carriesFiles(event)) {
                return false;
            }

            event.preventDefault();
            return true;
        },
        drop(event, view) {
            const address = droppedAddress(event.dataTransfer);
            if (!address && !hasFiles(event)) {
                return false;
            }

            event.preventDefault();
            dropPosition = view.posAtCoords({ x: event.clientX, y: event.clientY }) ?? view.state.selection.main.head;
            if (address) {
                insertWebAddress(view, address, event.dataTransfer);
            } else {
                post(event.dataTransfer.files);
            }
            return true;
        },
    });

    async function insertWebAddress(view, address, dataTransfer) {
        const plainText = dataTransfer.getData("text/plain") || address;
        const link = await linkWebAddress(address, dataTransfer.files?.[0]?.name ?? null, droppedLinkText(dataTransfer));
        insertAtDrop(view, link ?? plainText);
    }

    // The text may have changed while .NET asked to save the note first, so the position is kept within it.
    function insertAtDrop(view, text) {
        const position = Math.min(dropPosition ?? view.state.selection.main.head, view.state.doc.length);
        view.dispatch({
            changes: { from: position, insert: text },
            selection: { anchor: position + text.length },
            userEvent: "input.drop",
            scrollIntoView: true,
        });
        view.focus();
        return true;
    }

    return { extension, insertAtDrop };
}

// The first address in the drag's URI list, unless it's a file on this computer or a page of the app itself (a
// relative link dragged out of the preview).
function droppedAddress(dataTransfer) {
    const address = (dataTransfer?.getData?.("text/uri-list") ?? "")
        .split(/\r?\n/)
        .map(line => line.trim())
        .find(line => line && !line.startsWith("#"));
    const isLocal = address && (/^file:/i.test(address) || address.startsWith(`${window.location.origin}/`));
    return address && !isLocal ? address : null;
}

// The text of a dragged link, or the alt text of a dragged image, from the HTML the browser puts on the drag.
// DOMParser builds an inert document, so nothing in the HTML runs.
function droppedLinkText(dataTransfer) {
    const html = dataTransfer.getData("text/html");
    if (!html) {
        return null;
    }

    const page = new DOMParser().parseFromString(html, "text/html");
    const text = page.querySelector("a[href]")?.textContent || page.querySelector("img[alt]")?.getAttribute("alt") || "";
    return text.replace(/\s+/g, " ").trim() || null;
}

function defaultPost(files) {
    window.chrome?.webview?.postMessageWithAdditionalObjects("filesDropped", files);
}
