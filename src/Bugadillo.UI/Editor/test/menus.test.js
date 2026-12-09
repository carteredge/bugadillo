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
    function menuAt(classes, rect) {
        const root = document.createElement("div");
        const menu = document.createElement("ul");
        menu.className = classes;
        root.append(menu);
        vi.spyOn(menu, "getBoundingClientRect").mockReturnValue(rect);
        return { root, menu };
    }

    it("opens a submenu to the left when it would pass the right edge", () => {
        const { root, menu } = menuAt("menu-popup submenu", { left: 900, right: window.innerWidth + 50, top: 0, bottom: 100 });

        keepMenusInView(root);

        expect(menu.classList.contains("opens-left")).toBe(true);
    });

    it("moves a top-level menu left when it would pass the right edge, but not past the left", () => {
        const { root, menu } = menuAt("menu-popup", { left: 30, right: window.innerWidth + 50, top: 0, bottom: 100 });

        keepMenusInView(root);

        expect(menu.classList.contains("opens-left")).toBe(false);
        expect(menu.style.getPropertyValue("--menu-shift-left")).toBe("30px");
    });

    it("moves a menu up when it would pass the bottom edge, but not above the top", () => {
        const { root, menu } = menuAt("menu-popup", { left: 0, right: 100, top: 40, bottom: window.innerHeight + 100 });

        keepMenusInView(root);

        expect(menu.style.getPropertyValue("--menu-shift-up")).toBe("40px");
    });

    it("clears earlier adjustments when a menu fits", () => {
        const { root, menu } = menuAt("menu-popup submenu opens-left", { left: 0, right: 100, top: 0, bottom: 100 });
        menu.style.setProperty("--menu-shift-up", "10px");
        menu.style.setProperty("--menu-shift-left", "10px");

        keepMenusInView(root);

        expect(menu.classList.contains("opens-left")).toBe(false);
        expect(menu.style.getPropertyValue("--menu-shift-up")).toBe("0px");
        expect(menu.style.getPropertyValue("--menu-shift-left")).toBe("0px");
    });

    it("gives a submenu that fits its own zero shift, so it doesn't inherit its parent's", () => {
        const root = document.createElement("div");
        const parent = document.createElement("ul");
        const submenu = document.createElement("ul");
        parent.className = "menu-popup";
        submenu.className = "menu-popup submenu";
        parent.append(submenu);
        root.append(parent);
        vi.spyOn(parent, "getBoundingClientRect").mockReturnValue({ left: 0, right: 100, top: 40, bottom: window.innerHeight + 30 });
        vi.spyOn(submenu, "getBoundingClientRect").mockReturnValue({ left: 100, right: 200, top: 20, bottom: 60 });

        keepMenusInView(root);

        expect(parent.style.getPropertyValue("--menu-shift-up")).toBe("30px");
        expect(submenu.style.getPropertyValue("--menu-shift-up")).toBe("0px");
        expect(submenu.style.getPropertyValue("--menu-shift-left")).toBe("0px");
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
