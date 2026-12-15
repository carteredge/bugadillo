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

    // Scrolling a menu moves the item its open submenu belongs to, and resizing changes the room menus have.
    const reposition = () => keepMenusInView(root);

    document.addEventListener("mousedown", documentMousedown, true);
    root.addEventListener("keydown", menuKeydown);
    root.addEventListener("focusin", focusin);
    root.addEventListener("scroll", reposition, true);
    window.addEventListener("resize", reposition);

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
            root.removeEventListener("scroll", reposition, true);
            window.removeEventListener("resize", reposition);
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

// Menus are fixed-position, so a menu that scrolls doesn't clip its submenus, and are placed here after each
// render. A top-level menu opens below its anchor (the menu bar button, or the pointer for a context menu), or
// above it when only that fits, as in Windows; when neither fits, it takes the side with more room and scrolls. A
// submenu opens beside its item, to the left when there's no room on the right, and is moved up as far as needed,
// scrolling only when it's taller than the window. Scroll bars show only on menus that don't fit. Menus are placed
// parent first, so a submenu follows its parent's final position.
export function keepMenusInView(root) {
    for (const menu of root.querySelectorAll(".menu-popup")) {
        placeMenu(menu);
    }
}

function placeMenu(menu) {
    const isSubmenu = menu.classList.contains("submenu");
    const anchorElement = isSubmenu ? menu.parentElement.querySelector(".menu-item") : menu.parentElement;
    const anchor = anchorElement.getBoundingClientRect();

    // Moved to the corner to measure, so the window's edge doesn't narrow it. Its height cap is left alone while
    // measuring: lowering and raising the cap would lose a scrolled menu's position.
    menu.style.left = "0px";
    menu.style.top = "0px";
    const size = menu.getBoundingClientRect();
    const height = fullHeight(menu, size);

    let left = isSubmenu ? anchor.right : anchor.left;
    if (isSubmenu && left + size.width > window.innerWidth) {
        left = anchor.left - size.width;
    }

    const { top, room } = isSubmenu
        ? { top: clamp(anchor.top - firstItemOffset(menu), 0, window.innerHeight - Math.min(height, window.innerHeight)), room: window.innerHeight }
        : belowOrAbove(anchor, height);
    menu.style.maxHeight = `${room}px`;
    menu.style.left = `${clamp(left, 0, window.innerWidth - size.width)}px`;
    menu.style.top = `${top}px`;
    menu.dataset.placed = "";
}

// The height a menu would have without a cap: its content plus its border.
function fullHeight(menu, size) {
    return Math.max(size.height, menu.scrollHeight + menu.offsetHeight - menu.clientHeight);
}

// Never covers the anchor, so a menu bar menu stays below the bar. Room is the height the menu may take.
function belowOrAbove(anchor, height) {
    const spaceBelow = window.innerHeight - anchor.bottom;
    const spaceAbove = anchor.top;
    if (height <= spaceBelow || (height > spaceAbove && spaceBelow >= spaceAbove)) {
        return { top: anchor.bottom, room: spaceBelow };
    }

    return { top: Math.max(anchor.top - height, 0), room: spaceAbove };
}

// A submenu is raised by its padding and border, so its first item lines up with the item that opened it.
function firstItemOffset(menu) {
    const style = getComputedStyle(menu);
    return (parseFloat(style.paddingTop) || 0) + (parseFloat(style.borderTopWidth) || 0);
}

function clamp(value, lowest, highest) {
    return Math.max(lowest, Math.min(value, highest));
}