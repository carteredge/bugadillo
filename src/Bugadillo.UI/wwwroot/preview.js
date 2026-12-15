// Links in the preview are followed by the app, not the page: .NET decides how each one opens (LinkFollower).
// Without this, Blazor would treat a relative link as a page of the app and do nothing. Links to an element of the
// preview itself (headings, footnotes) scroll to it at once. Listening on the pane, which outlives the preview,
// keeps one registration for every time the preview is shown.
export function registerPreviewLinks(pane, dotnet) {
    function linkOf(event) {
        const link = event.target.closest?.(".preview a[href]");
        return link && pane.contains(link) ? link : null;
    }

    function click(event) {
        const link = linkOf(event);
        if (!link) {
            return;
        }

        event.preventDefault();
        event.stopPropagation();
        if (event.button !== 0) {
            return;
        }

        const href = link.getAttribute("href");
        const preview = link.closest(".preview");
        if (!(href.startsWith("#") && scrollToAnchor(preview, href.slice(1)))) {
            dotnet.invokeMethodAsync("FollowLink", href);
        }
    }

    pane.addEventListener("click", click);
    pane.addEventListener("auxclick", click);
    return {
        dispose: () => {
            pane.removeEventListener("click", click);
            pane.removeEventListener("auxclick", click);
        },
    };
}

export function scrollToAnchor(preview, anchor) {
    let id;
    try {
        id = decodeURIComponent(anchor);
    } catch {
        id = anchor;
    }

    const target = preview?.querySelector(`[id="${CSS.escape(id)}"]`);
    if (!target) {
        return false;
    }

    target.scrollIntoView({ block: "start" });
    return true;
}
