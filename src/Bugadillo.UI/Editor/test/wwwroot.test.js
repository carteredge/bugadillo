import { describe, expect, it } from "vitest";
import { captureFocus, focusFirst, holdFocus } from "../../wwwroot/focus.js";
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

describe("holdFocus", () => {
    function setUp() {
        const behind = document.createElement("textarea");
        const dialog = document.createElement("div");
        dialog.innerHTML = `<button class="ok">OK</button><button class="cancel">Cancel</button>`;
        document.body.append(behind, dialog);
        return { behind, dialog, ok: dialog.querySelector(".ok"), cancel: dialog.querySelector(".cancel") };
    }

    it("gives focus back to the dialog, and remembers what took it for when the dialog closes", () => {
        const { behind, dialog, ok, cancel } = setUp();
        const captured = captureFocus();
        ok.focus();
        const held = holdFocus(dialog, captured);

        cancel.focus();
        behind.focus();
        expect(document.activeElement).toBe(cancel);

        held.dispose();
        captured.restore();
        expect(document.activeElement).toBe(behind);
    });

    it("lets focus go once released, and works without a capture", () => {
        const { behind, dialog, ok } = setUp();
        ok.focus();
        const held = holdFocus(dialog, null);

        behind.focus();
        expect(document.activeElement).toBe(ok);

        held.dispose();
        behind.focus();
        expect(document.activeElement).toBe(behind);
    });

    it("leaves focus where it lands when nothing in the dialog had it", () => {
        const { behind, dialog } = setUp();
        holdFocus(dialog, captureFocus()).dispose();
        const held = holdFocus(dialog);

        behind.focus();

        expect(document.activeElement).toBe(behind);
        held.dispose();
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

    it("leaves a key to an element that owns it while focus is inside it", () => {
        const dotnet = fakeDotnet();
        const tree = document.createElement("div");
        tree.className = "explorer-tree";
        document.body.append(tree);
        const owners = [{ selector: ".explorer-tree", bindings: [{ command: "explorerNewFile", key: "+", control: true, shift: false, alt: false }] }];
        const registration = registerApplicationShortcuts(dotnet, bindings, owners);

        const inTree = key(tree, "+", { ctrlKey: true });
        const elsewhere = key(document.body, "+", { ctrlKey: true });

        expect(inTree.defaultPrevented).toBe(false);
        expect(elsewhere.defaultPrevented).toBe(true);
        expect(dotnet.invokeMethodAsync).toHaveBeenCalledTimes(1);
        registration.dispose();
        tree.remove();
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
    it("runs a chord's command on the key after its prefix, with or without Ctrl still held", () => {
        const ctrlK = { key: "k", control: true, shift: false, alt: false };
        const chords = [
            ...bindings,
            { command: "focusGroupLeft", key: "ArrowLeft", control: false, shift: false, alt: false, prefix: ctrlK },
            { command: "focusGroupLeft", key: "ArrowLeft", control: true, shift: false, alt: false, prefix: ctrlK },
            { command: "other", key: "ArrowLeft", control: false, shift: false, alt: false, prefix: { ...ctrlK, key: "j" } },
        ];
        const dotnet = fakeDotnet();
        const registration = registerApplicationShortcuts(dotnet, chords);

        const prefix = key(document.body, "k", { ctrlKey: true });
        key(document.body, "Control", { ctrlKey: true });
        const arrow = key(document.body, "ArrowLeft", { ctrlKey: true });
        key(document.body, "k", { ctrlKey: true });
        key(document.body, "ArrowLeft");

        expect(prefix.defaultPrevented).toBe(true);
        expect(arrow.defaultPrevented).toBe(true);
        expect(dotnet.invokeMethodAsync.mock.calls).toEqual([["RunCommand", "focusGroupLeft"], ["RunCommand", "focusGroupLeft"]]);
        registration.dispose();
    });

    it("lets the key after a prefix through when no chord uses it, and an arrow alone runs nothing", () => {
        const chords = [
            ...bindings,
            { command: "focusGroupLeft", key: "ArrowLeft", control: false, shift: false, alt: false, prefix: { key: "k", control: true, shift: false, alt: false } },
        ];
        const dotnet = fakeDotnet();
        const registration = registerApplicationShortcuts(dotnet, chords);

        key(document.body, "k", { ctrlKey: true });
        const other = key(document.body, "x");
        const arrow = key(document.body, "ArrowLeft");

        expect(other.defaultPrevented).toBe(false);
        expect(arrow.defaultPrevented).toBe(false);
        expect(dotnet.invokeMethodAsync).not.toHaveBeenCalled();
        registration.dispose();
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
