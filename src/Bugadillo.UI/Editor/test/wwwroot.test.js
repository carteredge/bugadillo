import { describe, expect, it } from "vitest";
import { captureFocus, focusFirst } from "../../wwwroot/focus.js";
import { keepOnOneLine } from "../../wwwroot/layout.js";
import { registerApplicationShortcuts } from "../../wwwroot/shortcuts.js";
import "../../wwwroot/bugadillo.js";
import { fakeDotnet, key } from "./helpers.js";

describe("captureFocus", () => {
    it("gives focus back to the element focused when it was captured", () => {
        const first = document.createElement("button");
        const second = document.createElement("button");
        document.body.append(first, second);
        first.focus();

        const captured = captureFocus();
        second.focus();
        captured.restore();

        expect(document.activeElement).toBe(first);
    });

    it("does nothing when that element is gone or nothing was focused", () => {
        const button = document.createElement("button");
        document.body.append(button);
        button.focus();
        const captured = captureFocus();
        button.remove();

        captured.restore();
        captureFocus().restore();

        expect(document.activeElement).toBe(document.body);
    });
});

describe("focusFirst", () => {
    it("focuses the first matching element, if any", () => {
        const root = document.createElement("div");
        root.innerHTML = `<input class="a"><input class="b">`;
        document.body.append(root);

        focusFirst(root, ".b");
        expect(document.activeElement).toBe(root.querySelector(".b"));

        focusFirst(root, ".missing");
        expect(document.activeElement).toBe(root.querySelector(".b"));
    });

    it("tries selectors in the order given, not in page order", () => {
        const root = document.createElement("div");
        root.innerHTML = `<button class="other">Other</button><button class="default">Default</button>`;
        document.body.append(root);

        focusFirst(root, "input", ".default", "button");

        expect(document.activeElement).toBe(root.querySelector(".default"));
    });
});

describe("keepOnOneLine", () => {
    function rowOfWidth(scrollWidth) {
        const row = document.createElement("div");
        Object.defineProperty(row, "clientWidth", { value: 300 });
        Object.defineProperty(row, "scrollWidth", { get: () => scrollWidth() });
        document.body.append(row);
        return row;
    }

    it("keeps a row that fits on one line, and stacks it once it overflows", () => {
        let width = 200;
        const row = rowOfWidth(() => width);
        row.classList.add("stacked");

        const fit = keepOnOneLine(row);
        expect(row.classList.contains("stacked")).toBe(false);

        width = 400;
        window.dispatchEvent(new Event("resize"));
        expect(row.classList.contains("stacked")).toBe(true);

        fit.dispose();
        width = 200;
        window.dispatchEvent(new Event("resize"));
        expect(row.classList.contains("stacked")).toBe(true);
    });
});

describe("registerApplicationShortcuts", () => {
    const bindings = [
        { command: "zoomIn", key: "+", control: true, shift: false, alt: false },
        { command: "find", key: "f", control: true, shift: true, alt: false },
    ];

    it("runs the command for a matching key and stops the key there", () => {
        const dotnet = fakeDotnet();
        const registration = registerApplicationShortcuts(dotnet, bindings);

        const event = key(document.body, "F", { ctrlKey: true, shiftKey: true });

        expect(event.defaultPrevented).toBe(true);
        expect(dotnet.invokeMethodAsync).toHaveBeenCalledWith("RunCommand", "find");
        registration.dispose();
    });

    it("reports releasing Ctrl, which settles Ctrl + Tab on a tab, until disposed", () => {
        const dotnet = fakeDotnet();
        const registration = registerApplicationShortcuts(dotnet, bindings);

        document.body.dispatchEvent(new KeyboardEvent("keyup", { key: "Shift", bubbles: true }));
        document.body.dispatchEvent(new KeyboardEvent("keyup", { key: "Control", bubbles: true }));
        registration.dispose();
        document.body.dispatchEvent(new KeyboardEvent("keyup", { key: "Control", bubbles: true }));

        expect(dotnet.invokeMethodAsync.mock.calls).toEqual([["ControlReleased"]]);
    });
    it("ignores Shift for symbols, whose character already reflects it", () => {
        const dotnet = fakeDotnet();
        const registration = registerApplicationShortcuts(dotnet, bindings);

        key(document.body, "+", { ctrlKey: true, shiftKey: true });

        expect(dotnet.invokeMethodAsync).toHaveBeenCalledWith("RunCommand", "zoomIn");
        registration.dispose();
    });

    it("leaves other keys alone and stops listening once disposed", () => {
        const dotnet = fakeDotnet();
        const registration = registerApplicationShortcuts(dotnet, bindings);

        expect(key(document.body, "f", { ctrlKey: true }).defaultPrevented).toBe(false);
        registration.dispose();
        key(document.body, "+", { ctrlKey: true });

        expect(dotnet.invokeMethodAsync).not.toHaveBeenCalled();
    });
});

describe("dropped files", () => {
    it.each(["dragover", "drop"])("can't replace the app on %s", type => {
        const event = new Event(type, { bubbles: true, cancelable: true });

        window.dispatchEvent(event);

        expect(event.defaultPrevented).toBe(true);
    });
});
