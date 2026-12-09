// The menu bar's browser side: the Alt key, keys inside open menus, clicks outside, focus, and keeping menus on
// screen. Which menu is open and what is highlighted is decided in C# (MenuNavigator).

const navigationKeys = new Set(["ArrowUp", "ArrowDown", "ArrowLeft", "ArrowRight", "Home", "End", "Enter", " ", "Escape"]);

function isMenuKey(event) {
    if (event.ctrlKey || event.altKey || event.metaKey) {
        return false;
    }

    return navigationKeys.has(event.key) || /^[a-z0-9]$/i.test(event.key);
}

function isAccessKeyChord(event, accessKeys) {
    return event.altKey && !event.ctrlKey && !event.metaKey && event.key.length === 1 && accessKeys.includes(event.key.toUpperCase());
}

// What every menu needs: keys inside it, clicks outside it, and giving focus back when it closes.
function registerMenu(dotnet, root) {
    let previousFocus = null;

    // The default must be prevented as the key is pressed, so keys meant for the menus are recognized here.
    const menuKeydown = event => {
        if (isMenuKey(event)) {
            event.preventDefault();
            event.stopPropagation();
            dotnet.invokeMethodAsync("HandleKey", event.key);
        } else if (event.key === "Tab") {
            dotnet.invokeMethodAsync("HandleKey", "Tab");
        }
    };

    const documentMousedown = event => {
        if (!root.contains(event.target)) {
            dotnet.invokeMethodAsync("CloseFromOutside");
        }
    };

    // Remembers where focus was before it entered the menus, to give it back when they close.
    const focusin = event => {
        if (event.relatedTarget && !root.contains(event.relatedTarget)) {
            previousFocus = event.relatedTarget;
        }
    };

    document.addEventListener("mousedown", documentMousedown, true);
    root.addEventListener("keydown", menuKeydown);
    root.addEventListener("focusin", focusin);

    return {
        focus: selector => root.querySelector(selector)?.focus(),
        restoreFocus: () => {
            const element = previousFocus;
            previousFocus = null;
            if (element && element.isConnected) {
                element.focus();
            } else if (root.contains(document.activeElement)) {
                document.activeElement.blur();
            }
        },
        dispose: () => {
            document.removeEventListener("mousedown", documentMousedown, true);
            root.removeEventListener("keydown", menuKeydown);
            root.removeEventListener("focusin", focusin);
        },
    };
}

export function registerContextMenu(dotnet, root) {
    return registerMenu(dotnet, root);
}

export function registerMenuBar(dotnet, root, accessKeys) {
    let altPressedAlone = false;
    const menu = registerMenu(dotnet, root);

    // Alt on its own toggles keyboard access to the menu bar, on release, as in Windows. Alt + a menu's letter opens it.
    const windowKeydown = event => {
        if (event.key === "Alt") {
            altPressedAlone = !event.ctrlKey && !event.shiftKey && !event.metaKey;
            return;
        }

        altPressedAlone = false;
        if (isAccessKeyChord(event, accessKeys)) {
            event.preventDefault();
            event.stopPropagation();
            dotnet.invokeMethodAsync("OpenByAccessKey", event.key.toUpperCase());
        }
    };

    const windowKeyup = event => {
        if (event.key === "Alt" && altPressedAlone) {
            altPressedAlone = false;
            event.preventDefault();
            dotnet.invokeMethodAsync("ToggleKeyboardAccess");
        }
    };

    window.addEventListener("keydown", windowKeydown, true);
    window.addEventListener("keyup", windowKeyup, true);

    return {
        ...menu,
        dispose: () => {
            window.removeEventListener("keydown", windowKeydown, true);
            window.removeEventListener("keyup", windowKeyup, true);
            menu.dispose();
        },
    };
}

// A submenu that would extend past the window's right edge opens to the left, and any other menu moves left.
// A menu that would pass the bottom moves up. Menus are measured parent first, so a submenu is placed after its
// parent has moved.
export function keepMenusInView(root) {
    for (const menu of root.querySelectorAll(".menu-popup")) {
        // Custom properties inherit, so every menu gets its own value; a submenu must not repeat its parent's shift.
        menu.classList.remove("opens-left");
        menu.style.setProperty("--menu-shift-up", "0px");
        menu.style.setProperty("--menu-shift-left", "0px");

        const rect = menu.getBoundingClientRect();
        if (rect.right > window.innerWidth && menu.classList.contains("submenu")) {
            menu.classList.add("opens-left");
        } else if (rect.right > window.innerWidth) {
            menu.style.setProperty("--menu-shift-left", `${Math.min(rect.right - window.innerWidth, Math.max(rect.left, 0))}px`);
        }

        if (rect.bottom > window.innerHeight) {
            menu.style.setProperty("--menu-shift-up", `${Math.min(rect.bottom - window.innerHeight, Math.max(rect.top, 0))}px`);
        }
    }
}
