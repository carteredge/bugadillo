// Remembers the focused element so a dialog or popup can give focus back when it closes. `replace` gives it a
// newer element to go back to instead (see holdFocus).
export function captureFocus() {
    let element = document.activeElement;
    return {
        restore: () => {
            if (element && element !== document.body && element.isConnected) {
                element.focus();
            }
        },
        replace: newer => {
            element = newer;
        },
    };
}

// Keeps focus in an open dialog: anything else that takes it, such as an editor that finishes loading behind the
// dialog, gives it straight back. That element is where focus goes when the dialog closes, through `captured`.
export function holdFocus(root, captured) {
    let inside = root.contains(document.activeElement) ? document.activeElement : null;
    const focusin = event => {
        if (root.contains(event.target)) {
            inside = event.target;
            return;
        }

        captured?.replace(event.target);
        inside?.focus();
    };

    document.addEventListener("focusin", focusin, true);
    return {
        dispose: () => document.removeEventListener("focusin", focusin, true),
    };
}

// Selectors are tried in order, and the first that matches anything wins. One selector list ("a, b") would
// instead pick whichever match comes first in the page.
export function focusFirst(root, ...selectors) {
    for (const selector of selectors) {
        const element = root.querySelector(selector);
        if (element) {
            element.focus();
            return;
        }
    }
}
