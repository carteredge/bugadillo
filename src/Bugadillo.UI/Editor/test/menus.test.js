import { describe, expect, it, vi } from "vitest";
import { keepMenusInView, registerContextMenu, registerMenuBar } from "../../wwwroot/menus.js";
import { fakeDotnet, key, mouse } from "./helpers.js";

function setUp() {
    const outside = document.createElement("button");
    const root = document.createElement("div");
    root.innerHTML = `<button data-menu-path="0">File</button><button data-menu-path="1">Edit</button>`;
    document.body.append(outside, root);
    const dotnet = fakeDotnet();
    const registration = registerMenuBar(dotnet, root, ["F", "E"]);
    return { root, outside, dotnet, registration, calls: () => dotnet.invokeMethodAsync.mock.calls };
}

function keyup(target, keyName, options = {}) {
    const event = new KeyboardEvent("keyup", { key: keyName, bubbles: true, cancelable: true, ...options });
    target.dispatchEvent(event);
    return event;
}

describe("the Alt key", () => {
    it("toggles keyboard access when pressed and released alone", () => {
        const { outside, calls } = setUp();

        key(outside, "Alt", { altKey: true });
        const release = keyup(outside, "Alt");

        expect(release.defaultPrevented).toBe(true);
        expect(calls()).toEqual([["ToggleKeyboardAccess"]]);
    });

    it("does nothing when another key was pressed with it", () => {
        const { outside, calls } = setUp();

        key(outside, "Alt", { altKey: true });
        key(outside, "ArrowUp", { altKey: true });
        keyup(outside, "Alt");

        expect(calls()).toEqual([]);
    });

    it("does nothing with Ctrl held, as in AltGr", () => {
        const { outside, calls } = setUp();

        key(outside, "Alt", { altKey: true, ctrlKey: true });
        keyup(outside, "Alt");
        keyup(outside, "Shift");

        expect(calls()).toEqual([]);
    });

    it("with a menu's letter opens that menu", () => {
        const { outside, calls } = setUp();

        const event = key(outside, "f", { altKey: true });

        expect(event.defaultPrevented).toBe(true);
        expect(calls()).toEqual([["OpenByAccessKey", "F"]]);
    });

    it("with any other letter is left alone", () => {
        const { outside, calls } = setUp();

        expect(key(outside, "q", { altKey: true }).defaultPrevented).toBe(false);
        expect(key(outside, "f", { altKey: true, ctrlKey: true }).defaultPrevented).toBe(false);
        expect(calls()).toEqual([]);
    });
});

describe("keys in the menus", () => {
    it.each(["ArrowDown", "ArrowLeft", "Home", "End", "Enter", " ", "Escape", "x", "7"])("sends %j to C# and prevents its default", keyName => {
        const { root, calls } = setUp();

        const event = key(root.firstElementChild, keyName);

        expect(event.defaultPrevented).toBe(true);
        expect(calls()).toEqual([["HandleKey", keyName]]);
    });

    it("lets Tab move focus but tells C#", () => {
        const { root, calls } = setUp();

        expect(key(root.firstElementChild, "Tab").defaultPrevented).toBe(false);
        expect(calls()).toEqual([["HandleKey", "Tab"]]);
    });

    it("leaves other keys and shortcuts alone", () => {
        const { root, calls } = setUp();

        expect(key(root.firstElementChild, "F5").defaultPrevented).toBe(false);
        expect(key(root.firstElementChild, "z", { ctrlKey: true }).defaultPrevented).toBe(false);
        expect(calls()).toEqual([]);
    });
});

describe("clicks", () => {
    it("outside the menu bar close it", () => {
        const { outside, calls } = setUp();

        mouse(outside, "mousedown");

        expect(calls()).toEqual([["CloseFromOutside"]]);
    });

    it("inside the menu bar are left to the menus", () => {
        const { root, calls } = setUp();

        mouse(root.firstElementChild, "mousedown");

        expect(calls()).toEqual([]);
    });
});

describe("focus", () => {
    it("moves to an element in the menus and returns where it came from", () => {
        const { root, outside, registration } = setUp();
        outside.focus();

        registration.focus("[data-menu-path='1']");
        expect(document.activeElement).toBe(root.lastElementChild);

        registration.restoreFocus();
        expect(document.activeElement).toBe(outside);
    });

    it("leaves the menus when there is nowhere to return to", () => {
        const { root, registration } = setUp();
        root.firstElementChild.focus();

        registration.restoreFocus();

        expect(document.activeElement).toBe(document.body);
    });

    it("does nothing when focus is already elsewhere", () => {
        const { outside, registration } = setUp();
        outside.focus();

        registration.restoreFocus();
        registration.focus("[data-menu-path='9']");

        expect(document.activeElement).toBe(outside);
    });
});

describe("dispose", () => {
    it("removes every listener", () => {
        const { root, outside, registration, calls } = setUp();

        registration.dispose();
        key(outside, "f", { altKey: true });
        key(root.firstElementChild, "ArrowDown");
        mouse(outside, "mousedown");
        key(outside, "Alt", { altKey: true });
        keyup(outside, "Alt");

        expect(calls()).toEqual([]);
    });
});

describe("keepMenusInView", () => {
    function rect(left, top, width, height) {
        return { left, top, right: left + width, bottom: top + height, width, height };
    }

    // A menu of the given size under an anchor at the given place; submenus hang from an item in a parent menu.
    function menuUnder(anchorRect, size, { submenu = false } = {}) {
        const root = document.createElement("div");
        const anchor = document.createElement(submenu ? "li" : "div");
        const item = document.createElement("div");
        const menu = document.createElement("ul");
        item.className = "menu-item";
        menu.className = submenu ? "menu-popup submenu" : "menu-popup";
        anchor.append(item, menu);
        root.append(anchor);
        document.body.append(root);
        vi.spyOn(submenu ? item : anchor, "getBoundingClientRect").mockReturnValue(anchorRect);
        vi.spyOn(menu, "getBoundingClientRect").mockReturnValue(size);
        return { root, menu };
    }

    const position = menu => [menu.style.left, menu.style.top];

    it("opens a top-level menu below its anchor, caps its height at the room there, and shows it", () => {
        const { root, menu } = menuUnder(rect(40, 0, 30, 20), rect(0, 0, 200, 300));

        keepMenusInView(root);

        expect(position(menu)).toEqual(["40px", "20px"]);
        expect(menu.style.maxHeight).toBe(`${window.innerHeight - 20}px`);
        expect(menu.dataset.placed).toBe("");
    });

    it("moves a menu left to stay in the window, and opens it above its anchor when only that fits", () => {
        const { root, menu } = menuUnder(rect(window.innerWidth - 50, window.innerHeight - 100, 0, 0), rect(0, 0, 200, 300));

        keepMenusInView(root);

        expect(position(menu)).toEqual([`${window.innerWidth - 200}px`, `${window.innerHeight - 400}px`]);
    });

    it("never moves a menu left of the window", () => {
        const { root, menu } = menuUnder(rect(0, 0, 30, 20), rect(0, 0, window.innerWidth + 10, 100));

        keepMenusInView(root);

        expect(menu.style.left).toBe("0px");
    });

    it("keeps a menu that fits on neither side below its anchor when there's more room there, and caps it to scroll", () => {
        const { root, menu } = menuUnder(rect(0, 0, 30, 20), rect(0, 0, 200, window.innerHeight));

        keepMenusInView(root);

        expect(menu.style.top).toBe("20px");
        expect(menu.style.maxHeight).toBe(`${window.innerHeight - 20}px`);
    });

    it("puts a menu that fits on neither side above its anchor when there's more room there", () => {
        const { root, menu } = menuUnder(rect(0, window.innerHeight - 100, 0, 0), rect(0, 0, 200, window.innerHeight));

        keepMenusInView(root);

        expect(menu.style.top).toBe("0px");
        expect(menu.style.maxHeight).toBe(`${window.innerHeight - 100}px`);
    });

    it("measures a menu that already scrolls by its content, not its capped size", () => {
        const { root, menu } = menuUnder(rect(0, 380, 30, 20), rect(0, 0, 200, 200));
        Object.defineProperty(menu, "scrollHeight", { value: 600 });

        keepMenusInView(root);

        expect(menu.style.top).toBe("0px");
        expect(menu.style.maxHeight).toBe("380px");
    });

    it("moves a submenu up to stay in the window", () => {
        const { root, menu } = menuUnder(rect(100, window.innerHeight - 30, 200, 24), rect(0, 0, 150, 100), { submenu: true });

        keepMenusInView(root);

        expect(menu.style.top).toBe(`${window.innerHeight - 100}px`);
    });

    it("opens a submenu beside its item, lined up with it", () => {
        const { root, menu } = menuUnder(rect(100, 50, 200, 24), rect(0, 0, 150, 100), { submenu: true });
        menu.style.paddingTop = "4px";
        menu.style.borderTopWidth = "1px";
        menu.style.borderTopStyle = "solid";

        keepMenusInView(root);

        expect(position(menu)).toEqual(["300px", "45px"]);
    });

    it("opens a submenu to the left when there's no room on the right", () => {
        const { root, menu } = menuUnder(rect(window.innerWidth - 220, 50, 200, 24), rect(0, 0, 150, 100), { submenu: true });

        keepMenusInView(root);

        expect(menu.style.left).toBe(`${window.innerWidth - 370}px`);
    });

    it("places menus again when one scrolls or the window resizes, until disposed", () => {
        const { root, menu } = menuUnder(rect(40, 0, 30, 20), rect(0, 0, 200, 300));
        const registration = registerContextMenu(fakeDotnet(), root);

        menu.dispatchEvent(new Event("scroll"));
        expect(menu.style.left).toBe("40px");

        menu.style.left = "";
        window.dispatchEvent(new Event("resize"));
        expect(menu.style.left).toBe("40px");

        menu.style.left = "";
        registration.dispose();
        window.dispatchEvent(new Event("resize"));
        expect(menu.style.left).toBe("");
    });
});
describe("registerContextMenu", () => {
    function setUpContextMenu() {
        const outside = document.createElement("button");
        const root = document.createElement("div");
        root.innerHTML = `<ul data-menu-list="0" tabindex="-1"><li data-menu-path="0-0" tabindex="-1">Cut</li></ul>`;
        document.body.append(outside, root);
        const dotnet = fakeDotnet();
        const registration = registerContextMenu(dotnet, root);
        return { root, outside, registration, calls: () => dotnet.invokeMethodAsync.mock.calls };
    }

    it("sends keys inside it to C# and closes on a click outside", () => {
        const { root, outside, calls } = setUpContextMenu();

        key(root.querySelector("li"), "ArrowDown");
        mouse(outside, "mousedown");

        expect(calls()).toEqual([["HandleKey", "ArrowDown"], ["CloseFromOutside"]]);
    });

    it("leaves the Alt key to the menu bar", () => {
        const { outside, calls } = setUpContextMenu();

        key(outside, "Alt", { altKey: true });
        keyup(outside, "Alt");
        key(outside, "f", { altKey: true });

        expect(calls()).toEqual([]);
    });

    it("gives focus back to where it came from", () => {
        const { root, outside, registration } = setUpContextMenu();
        outside.focus();

        registration.focus("[data-menu-list='0']");
        expect(document.activeElement).toBe(root.firstElementChild);

        registration.restoreFocus();
        expect(document.activeElement).toBe(outside);
    });

    it("removes its listeners when disposed", () => {
        const { root, outside, registration, calls } = setUpContextMenu();

        registration.dispose();
        key(root.querySelector("li"), "ArrowDown");
        mouse(outside, "mousedown");

        expect(calls()).toEqual([]);
    });
});
