import { afterEach, describe, expect, it, vi } from "vitest";
import { registerTabStrip } from "../../wwwroot/tabs.js";
import { fakeDotnet } from "./helpers.js";

// Tabs 100 pixels wide, side by side, in a strip 250 pixels wide that starts 30 pixels down. jsdom doesn't lay pages
// out, so the boxes are given. The first tabs are pinned when asked.
function strip(pinnedCount = 0) {
    const element = document.createElement("div");
    element.getBoundingClientRect = () => ({ left: 0, right: 250, top: 30, height: 32 });
    ["a", "b", "c"].forEach((id, index) => {
        const tab = document.createElement("div");
        tab.id = `tab-${id}`;
        tab.setAttribute("role", "tab");
        tab.className = index === 1 ? "tab active" : "tab";
        tab.classList.toggle("pinned", index < pinnedCount);
        tab.dataset.tabId = id;
        tab.innerHTML = "<span>title</span><button>x</button>";
        tab.getBoundingClientRect = () => ({ left: index * 100, right: index * 100 + 100, top: 30, width: 100, height: 32 });
        tab.scrollIntoView = vi.fn();
        element.append(tab);
    });
    document.body.append(element);
    return element;
}

function indicator() {
    const element = document.createElement("div");
    document.body.append(element);
    return element;
}

function pointer(target, type, x, button = 0, y = 40) {
    target.dispatchEvent(new MouseEvent(type, { bubbles: true, cancelable: true, clientX: x, clientY: y, button }));
}

const ghost = () => document.querySelector(".tab-drag-ghost");

describe("registerTabStrip", () => {
    afterEach(() => document.body.replaceChildren());

    it("moves a dragged tab to where it's dropped, and the click after it chooses nothing", () => {
        const element = strip();
        const dotnet = fakeDotnet();
        registerTabStrip(element, indicator(), dotnet, 4);
        const [first] = element.querySelectorAll(".tab");
        const clicked = vi.fn();
        first.addEventListener("click", clicked);

        pointer(first, "pointerdown", 10);
        pointer(window, "pointermove", 12);
        pointer(window, "pointermove", 260);
        expect(first.classList.contains("dragging")).toBe(true);
        pointer(window, "pointerup", 260);
        first.click();

        expect(dotnet.invokeMethodAsync).toHaveBeenCalledWith("MoveTab", "a", 2);
        expect(first.classList.contains("dragging")).toBe(false);
        expect(clicked).not.toHaveBeenCalled();
        first.click();
        expect(clicked).toHaveBeenCalledTimes(1);
    });

    it("shows a copy of the dragged tab at the pointer and a line where it will land", () => {
        const element = strip();
        const line = indicator();
        registerTabStrip(element, line, fakeDotnet(), 4);
        const [first] = element.querySelectorAll(".tab");

        pointer(first, "pointerdown", 10, 0, 40);
        pointer(window, "pointermove", 12);
        expect(ghost()).toBeNull();
        pointer(window, "pointermove", 160, 0, 50);

        expect(ghost().textContent).toBe(first.textContent);
        expect(ghost().id).toBe("");
        expect(ghost().getAttribute("role")).toBeNull();
        expect(ghost().getAttribute("aria-hidden")).toBe("true");
        expect([ghost().style.left, ghost().style.top, ghost().style.width, ghost().style.height]).toEqual(["150px", "40px", "100px", "32px"]);
        expect(line.classList.contains("shown")).toBe(true);
        expect([line.style.left, line.style.top, line.style.height]).toEqual(["200px", "30px", "32px"]);

        pointer(window, "pointermove", 20);
        expect(line.style.left).toBe("100px");

        pointer(window, "pointerup", 20);
        expect(ghost()).toBeNull();
        expect(line.classList.contains("shown")).toBe(false);
    });

    it("keeps the line inside the strip when the gap is scrolled out of view", () => {
        const element = strip();
        const line = indicator();
        registerTabStrip(element, line, fakeDotnet(), 4);
        const [first] = element.querySelectorAll(".tab");

        pointer(first, "pointerdown", 10);
        pointer(window, "pointermove", 400);

        expect(line.style.left).toBe("250px");
    });

    it("marks only places among tabs of the same kind, as pinned tabs stay first", () => {
        const element = strip(1);
        const line = indicator();
        const dotnet = fakeDotnet();
        registerTabStrip(element, line, dotnet, 4);
        const [pinned, , last] = element.querySelectorAll(".tab");

        pointer(pinned, "pointerdown", 10);
        pointer(window, "pointermove", 260);
        expect(line.style.left).toBe("100px");
        pointer(window, "pointerup", 260);

        pointer(last, "pointerdown", 210);
        pointer(window, "pointermove", 5);
        expect(line.style.left).toBe("100px");
        pointer(window, "pointerup", 5);

        expect(dotnet.invokeMethodAsync.mock.calls).toEqual([["MoveTab", "a", 0], ["MoveTab", "c", 1]]);
    });

    it("marks the tab's own place when it's the only one", () => {
        const element = strip();
        const [, second, third] = element.querySelectorAll(".tab");
        second.remove();
        third.remove();
        const line = indicator();
        registerTabStrip(element, line, fakeDotnet(), 4);

        pointer(element.querySelector(".tab"), "pointerdown", 10);
        pointer(window, "pointermove", 80);

        expect(line.style.left).toBe("0px");
    });

    it("drops nothing when the pointer is cancelled", () => {
        const element = strip();
        const line = indicator();
        const dotnet = fakeDotnet();
        registerTabStrip(element, line, dotnet, 4);
        const [first] = element.querySelectorAll(".tab");

        pointer(first, "pointerdown", 10);
        pointer(window, "pointermove", 260);
        pointer(window, "pointercancel", 260);
        pointer(window, "pointerup", 260);
        pointer(window, "pointercancel", 260);

        expect(dotnet.invokeMethodAsync).not.toHaveBeenCalled();
        expect(ghost()).toBeNull();
        expect(first.classList.contains("dragging")).toBe(false);
        expect(line.classList.contains("shown")).toBe(false);
    });

    it("opens a new tab at the end on a double click past the tabs, but not on a tab", () => {
        const element = strip();
        const dotnet = fakeDotnet();
        registerTabStrip(element, indicator(), dotnet);

        element.querySelector(".tab").dispatchEvent(new MouseEvent("dblclick", { bubbles: true }));
        element.dispatchEvent(new MouseEvent("dblclick", { bubbles: true, button: 2 }));
        expect(dotnet.invokeMethodAsync).not.toHaveBeenCalled();

        element.dispatchEvent(new MouseEvent("dblclick", { bubbles: true }));
        expect(dotnet.invokeMethodAsync).toHaveBeenCalledWith("NewTabAtEnd");
    });

    it("leaves clicks, buttons, and other mouse buttons alone", () => {
        const element = strip();
        const dotnet = fakeDotnet();
        registerTabStrip(element, indicator(), dotnet);
        const [first] = element.querySelectorAll(".tab");

        pointer(first, "pointerdown", 10);
        pointer(window, "pointerup", 10);
        pointer(first.querySelector("button"), "pointerdown", 10);
        pointer(window, "pointermove", 300);
        pointer(first, "pointerdown", 10, 2);
        pointer(window, "pointermove", 300);
        pointer(window, "pointerup", 300);
        pointer(window, "pointermove", 300);

        expect(dotnet.invokeMethodAsync).not.toHaveBeenCalled();
    });

    it("scrolls sideways with the wheel and keeps the active tab in view", () => {
        const element = strip();
        const registration = registerTabStrip(element, indicator(), fakeDotnet());

        const wheel = new WheelEvent("wheel", { deltaY: 40, cancelable: true });
        element.dispatchEvent(wheel);
        element.dispatchEvent(new WheelEvent("wheel", { deltaX: 40, deltaY: 40 }));
        registration.scrollToActive();

        expect(element.scrollLeft).toBe(40);
        expect(wheel.defaultPrevented).toBe(true);
        expect(element.querySelector(".active").scrollIntoView).toHaveBeenCalledWith({ block: "nearest", inline: "nearest" });
    });

    it("ends a drag in progress when disposed", () => {
        const element = strip();
        const line = indicator();
        const registration = registerTabStrip(element, line, fakeDotnet(), 4);

        pointer(element.querySelector(".tab"), "pointerdown", 10);
        pointer(window, "pointermove", 260);
        registration.dispose();

        expect(ghost()).toBeNull();
        expect(line.classList.contains("shown")).toBe(false);
    });

    it("stops listening when disposed", () => {
        const element = strip();
        const dotnet = fakeDotnet();
        registerTabStrip(element, indicator(), dotnet).dispose();
        const [first] = element.querySelectorAll(".tab");

        pointer(first, "pointerdown", 10);
        pointer(window, "pointermove", 260);
        pointer(window, "pointerup", 260);
        element.dispatchEvent(new MouseEvent("dblclick", { bubbles: true }));

        expect(dotnet.invokeMethodAsync).not.toHaveBeenCalled();
    });
});
