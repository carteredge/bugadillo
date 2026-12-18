// Application shortcuts work wherever focus is, so they're caught before the editor or any other element sees them.
// For single characters other than letters, the character typed already reflects Shift, so Shift isn't compared.
// A binding with a prefix is a chord: the prefix (such as Ctrl + K) is caught and waits for the next key, which runs
// the binding it matches, or goes on as usual when none does. An element can own keys while it has focus (owners:
// [{ selector, bindings }], such as the explorer's tree owning Ctrl + N); those keys are left for it.

const modifierKeys = new Set(["Control", "Shift", "Alt", "Meta"]);

function isShiftIgnored(key) {
    return key.length === 1 && key.toLowerCase() === key.toUpperCase();
}

function matches(binding, event) {
    return event.key.toLowerCase() === binding.key.toLowerCase()
        && event.ctrlKey === binding.control
        && event.altKey === binding.alt
        && (isShiftIgnored(binding.key) || event.shiftKey === binding.shift);
}

const samePrefix = (first, second) =>
    first.key === second.key && first.control === second.control && first.shift === second.shift && first.alt === second.alt;

export function registerApplicationShortcuts(dotnet, bindings, owners = []) {
    let pendingPrefix = null;

    const isOwned = event => owners.some(owner =>
        event.target?.closest?.(owner.selector) && owner.bindings.some(binding => matches(binding, event)));

    const run = (event, binding) => {
        event.preventDefault();
        event.stopPropagation();
        dotnet.invokeMethodAsync("RunCommand", binding.command);
    };

    const afterPrefix = event => {
        if (modifierKeys.has(event.key)) {
            return;
        }

        const prefix = pendingPrefix;
        pendingPrefix = null;
        const binding = bindings.find(candidate => candidate.prefix && samePrefix(candidate.prefix, prefix) && matches(candidate, event));
        if (binding) {
            run(event, binding);
        }
    };

    const listener = event => {
        if (pendingPrefix) {
            afterPrefix(event);
            return;
        }

        if (isOwned(event)) {
            return;
        }

        const binding = bindings.find(candidate => !candidate.prefix && matches(candidate, event));
        if (binding) {
            run(event, binding);
            return;
        }

        const prefix = bindings.find(candidate => candidate.prefix && matches(candidate.prefix, event))?.prefix;
        if (prefix) {
            pendingPrefix = prefix;
            event.preventDefault();
            event.stopPropagation();
        }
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
