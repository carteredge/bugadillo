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

export function focusFirst(root, selector) {
    root.querySelector(selector)?.focus();
}
