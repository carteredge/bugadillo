// Application shortcuts work wherever focus is, so they're caught before the editor or any other element sees them.
// For single characters other than letters, the character typed already reflects Shift, so Shift isn't compared.

function isShiftIgnored(key) {
    return key.length === 1 && key.toLowerCase() === key.toUpperCase();
}

function matches(binding, event) {
    return event.key.toLowerCase() === binding.key.toLowerCase()
        && event.ctrlKey === binding.control
        && event.altKey === binding.alt
        && (isShiftIgnored(binding.key) || event.shiftKey === binding.shift);
}

export function registerApplicationShortcuts(dotnet, bindings) {
    const listener = event => {
        const binding = bindings.find(candidate => matches(candidate, event));
        if (!binding) {
            return;
        }

        event.preventDefault();
        event.stopPropagation();
        dotnet.invokeMethodAsync("RunCommand", binding.command);
    };

    // Ctrl + Tab steps through recently used tabs while Ctrl is held; releasing it settles on the tab reached.
    const release = event => {
        if (event.key === "Control") {
            dotnet.invokeMethodAsync("ControlReleased");
        }
    };

    window.addEventListener("keydown", listener, { capture: true });
    window.addEventListener("keyup", release, { capture: true });
    return {
        dispose: () => {
            window.removeEventListener("keydown", listener, { capture: true });
            window.removeEventListener("keyup", release, { capture: true });
        },
    };
}
