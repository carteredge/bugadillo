// Remembers the focused element so a dialog or popup can give focus back when it closes.
export function captureFocus() {
    const element = document.activeElement;
    return {
        restore: () => {
            if (element && element !== document.body && element.isConnected) {
                element.focus();
            }
        },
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
