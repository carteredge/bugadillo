// Links in the preview are followed by the app, not the page: .NET decides how each one opens (LinkFollower).
// Without this, Blazor would treat a relative link as a page of the app and do nothing. Links to an element of the
// preview itself (headings, footnotes) scroll to it at once. Listening on the pane, which outlives the preview,
// keeps one registration for every time the preview is shown. It also remembers each preview's scroll position (see
// scrollTopOf).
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

    // Scrolling doesn't bubble, so it's heard on the way down.
    function scroll(event) {
        if (event.target.classList?.contains("preview") && isShown(event.target)) {
            remembered.set(event.target, event.target.scrollTop);
        }
    }

    pane.addEventListener("click", click);
    pane.addEventListener("auxclick", click);
    pane.addEventListener("scroll", scroll, true);
    return {
        dispose: () => {
            pane.removeEventListener("click", click);
            pane.removeEventListener("auxclick", click);
            pane.removeEventListener("scroll", scroll, true);
        },
    };
}

const remembered = new WeakMap();

const isShown = element => element.getClientRects().length > 0;

// For a tab moving to another window or recorded for the session, which shows the preview scrolled as it was. A
// preview in a tab that isn't showing reads its scroll position as 0, so it reports the one it last showed.
export const scrollTopOf = element => (isShown(element) ? element.scrollTop : remembered.get(element) ?? element.scrollTop);

export function scrollTo(element, top) {
    element.scrollTop = top;
    remembered.set(element, top);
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
