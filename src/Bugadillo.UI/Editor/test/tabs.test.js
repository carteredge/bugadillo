import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { registerGroupArea, registerTabStrip } from "../../wwwroot/tabs.js";
import { fakeDotnet } from "./helpers.js";

// jsdom doesn't lay pages out, so every box is given. A box is { left, top, width, height }.
function giveBox(element, { left, top, width, height }) {
    element.getBoundingClientRect = () => ({ left, top, width, height, right: left + width, bottom: top + height });
}

// A strip of tabs 100 pixels wide, side by side from `left`, 32 pixels high from `top`. The first tabs are pinned
// when asked.
function strip(groupId, ids, { left = 0, top = 0, width = 300, pinnedCount = 0 } = {}) {
    const element = document.createElement("div");
    element.className = "tab-strip";
    element.dataset.groupId = groupId;
    giveBox(element, { left, top, width, height: 32 });
    ids.forEach((id, index) => {
        const tab = document.createElement("div");
        tab.id = `tab-${id}`;
        tab.setAttribute("role", "tab");
        tab.className = index === 0 ? "tab active" : "tab";
        tab.classList.toggle("pinned", index < pinnedCount);
        tab.dataset.tabId = id;
        tab.innerHTML = "<span>title</span><button>x</button>";
        giveBox(tab, { left: left + index * 100, top, width: 100, height: 32 });
        tab.scrollIntoView = vi.fn();
        element.append(tab);
    });
    return element;
}

// A group's content, below its strip.
function frame(groupId, tabCount, box) {
    const element = document.createElement("div");
    element.className = "group-frame";
    element.dataset.groupId = groupId;
    element.dataset.tabCount = String(tabCount);
    giveBox(element, box);
    return element;
}

function divider(splitId, index, orientation) {
    const element = document.createElement("div");
    element.className = "group-divider";
    element.dataset.splitId = splitId;
    element.dataset.index = String(index);
    element.dataset.orientation = orientation;
    element.setPointerCapture = vi.fn();
    return element;
}

function pointer(target, type, x, y = 10, button = 0) {
    target.dispatchEvent(new MouseEvent(type, { bubbles: true, cancelable: true, clientX: x, clientY: y, button }));
}

const ghost = () => document.querySelector(".tab-drag-ghost");

describe("registerTabStrip", () => {
    afterEach(() => document.body.replaceChildren());

    it("scrolls sideways with the wheel and keeps the active tab in view", () => {
        const element = strip("g", ["a", "b", "c"]);
        document.body.append(element);
        const registration = registerTabStrip(element, fakeDotnet());

        const wheel = new WheelEvent("wheel", { deltaY: 40, cancelable: true });
        element.dispatchEvent(wheel);
        element.dispatchEvent(new WheelEvent("wheel", { deltaX: 40, deltaY: 40 }));
        element.dispatchEvent(new WheelEvent("wheel", { deltaY: 0 }));
        registration.scrollToActive();

        expect(element.scrollLeft).toBe(40);
        expect(wheel.defaultPrevented).toBe(true);
        expect(element.querySelector(".active").scrollIntoView).toHaveBeenCalledWith({ block: "nearest", inline: "nearest" });
    });

    it("opens a new tab at the end on a double click past the tabs, but not on a tab", () => {
        const element = strip("g", ["a"]);
        document.body.append(element);
        const dotnet = fakeDotnet();
        registerTabStrip(element, dotnet);

        element.querySelector(".tab").dispatchEvent(new MouseEvent("dblclick", { bubbles: true }));
        element.dispatchEvent(new MouseEvent("dblclick", { bubbles: true, button: 2 }));
        expect(dotnet.invokeMethodAsync).not.toHaveBeenCalled();

        element.dispatchEvent(new MouseEvent("dblclick", { bubbles: true }));
        expect(dotnet.invokeMethodAsync).toHaveBeenCalledWith("NewTabAtEnd");
    });

    it("closes an unpinned tab on a middle click, without starting the browser's middle-button scrolling", () => {
        const element = strip("g", ["a", "b"], { pinnedCount: 1 });
        document.body.append(element);
        const dotnet = fakeDotnet();
        registerTabStrip(element, dotnet);
        const [pinned, unpinned] = element.querySelectorAll(".tab");
        const middleDown = new MouseEvent("mousedown", { bubbles: true, cancelable: true, button: 1 });
        const leftDown = new MouseEvent("mousedown", { bubbles: true, cancelable: true, button: 0 });

        unpinned.dispatchEvent(middleDown);
        unpinned.dispatchEvent(leftDown);
        pinned.dispatchEvent(new MouseEvent("auxclick", { bubbles: true, button: 1 }));
        unpinned.dispatchEvent(new MouseEvent("auxclick", { bubbles: true, button: 2 }));
        element.dispatchEvent(new MouseEvent("auxclick", { bubbles: true, button: 1 }));
        expect(dotnet.invokeMethodAsync).not.toHaveBeenCalled();

        unpinned.querySelector("span").dispatchEvent(new MouseEvent("auxclick", { bubbles: true, button: 1 }));
        expect(dotnet.invokeMethodAsync).toHaveBeenCalledWith("CloseTab", "b");
        expect(middleDown.defaultPrevented).toBe(true);
        expect(leftDown.defaultPrevented).toBe(false);
    });

    it("stops listening when disposed", () => {
        const element = strip("g", ["a"]);
        document.body.append(element);
        const dotnet = fakeDotnet();
        registerTabStrip(element, dotnet).dispose();
        const middleDown = new MouseEvent("mousedown", { bubbles: true, cancelable: true, button: 1 });

        element.dispatchEvent(new MouseEvent("dblclick", { bubbles: true }));
        element.dispatchEvent(new WheelEvent("wheel", { deltaY: 40 }));
        element.querySelector(".tab").dispatchEvent(middleDown);
        element.querySelector(".tab").dispatchEvent(new MouseEvent("auxclick", { bubbles: true, button: 1 }));

        expect(dotnet.invokeMethodAsync).not.toHaveBeenCalled();
        expect(element.scrollLeft).toBe(0);
        expect(middleDown.defaultPrevented).toBe(false);
    });
});

describe("registerGroupArea", () => {
    let area;
    let indicator;
    let shade;
    let dotnet;

    // Two groups side by side, each 300 wide: group "l" with tabs a and b, group "r" with tab c. Their content is
    // 300 high below their strips.
    function setUp({ pinnedCount = 0, rightTabs = ["c"] } = {}) {
        area = document.createElement("div");
        giveBox(area, { left: 0, top: 0, width: 600, height: 400 });
        area.append(
            strip("l", ["a", "b"], { pinnedCount }),
            strip("r", rightTabs, { left: 300 }),
            frame("l", 2, { left: 0, top: 32, width: 300, height: 300 }),
            frame("r", rightTabs.length, { left: 300, top: 32, width: 300, height: 300 }),
            divider("split", 0, "Row"));
        indicator = document.createElement("div");
        shade = document.createElement("div");
        area.append(indicator, shade);
        document.body.append(area);
        dotnet = fakeDotnet();
        return registerGroupArea(area, indicator, shade, dotnet, { dragThreshold: 4, minimumGroupSize: 60, edgeFraction: 0.25 });
    }

    const tab = id => area.querySelector(`#tab-${id}`);

    beforeEach(() => {
        vi.stubGlobal("requestAnimationFrame", callback => {
            callback();
            return 1;
        });
        vi.stubGlobal("cancelAnimationFrame", vi.fn());
    });

    afterEach(() => {
        vi.unstubAllGlobals();
        document.body.replaceChildren();
    });

    it("shows a copy of the dragged tab at the pointer and a line where it will land in a strip", () => {
        setUp();

        pointer(tab("a"), "pointerdown", 10, 10);
        pointer(window, "pointermove", 12, 10);
        expect(ghost()).toBeNull();
        pointer(window, "pointermove", 160, 20);

        expect(ghost().textContent).toBe(tab("a").textContent);
        expect([ghost().id, ghost().getAttribute("role"), ghost().getAttribute("aria-hidden")]).toEqual(["", null, "true"]);
        expect([ghost().style.left, ghost().style.top, ghost().style.width, ghost().style.height]).toEqual(["150px", "10px", "100px", "32px"]);
        expect(tab("a").classList.contains("dragging")).toBe(true);
        expect([indicator.classList.contains("shown"), indicator.style.left, indicator.style.height]).toEqual([true, "200px", "32px"]);
        expect(shade.classList.contains("shown")).toBe(false);

        pointer(window, "pointerup", 160, 20);
        expect(dotnet.invokeMethodAsync).toHaveBeenCalledWith("MoveTab", "a", "l", 1);
        expect(ghost()).toBeNull();
        expect(indicator.classList.contains("shown")).toBe(false);
        expect(tab("a").classList.contains("dragging")).toBe(false);
    });

    it("moves a tab into another group's strip, and the click after the drag chooses nothing", () => {
        setUp();
        const clicked = vi.fn();
        tab("b").addEventListener("click", clicked);

        pointer(tab("b"), "pointerdown", 110);
        pointer(window, "pointermove", 420, 10);
        expect(indicator.style.left).toBe("400px");
        pointer(window, "pointerup", 420, 10);
        tab("b").click();
        expect(clicked).not.toHaveBeenCalled();
        tab("b").click();
        expect(clicked).toHaveBeenCalledTimes(1);

        expect(dotnet.invokeMethodAsync).toHaveBeenCalledWith("MoveTab", "b", "r", 1);
    });

    it("marks an empty strip's start", () => {
        setUp({ rightTabs: [] });

        pointer(tab("a"), "pointerdown", 10);
        pointer(window, "pointermove", 450, 10);
        expect(indicator.style.left).toBe("300px");
        pointer(window, "pointerup", 450, 10);
        expect(dotnet.invokeMethodAsync).toHaveBeenCalledWith("MoveTab", "a", "r", 0);
    });

    it("keeps the line inside the strip when the gap is scrolled out of view", () => {
        setUp();
        tab("c").getBoundingClientRect = () => ({ left: 700, top: 0, width: 100, height: 32, right: 800, bottom: 32 });

        pointer(tab("a"), "pointerdown", 10);
        pointer(window, "pointermove", 590, 10);

        expect(indicator.style.left).toBe("600px");
    });

    it("keeps pinned tabs first in the marked place", () => {
        setUp({ pinnedCount: 1 });

        pointer(tab("a"), "pointerdown", 10);
        pointer(window, "pointermove", 590, 10);
        pointer(window, "pointerup", 590, 10);
        pointer(tab("b"), "pointerdown", 110);
        pointer(window, "pointermove", 5, 10);
        expect(indicator.style.left).toBe("100px");
        pointer(window, "pointerup", 5, 10);

        expect(dotnet.invokeMethodAsync.mock.calls).toEqual([["MoveTab", "a", "r", 0], ["MoveTab", "b", "l", 1]]);
    });

    it("shades a whole group to move the tab into it, or half of one to split it", () => {
        setUp();

        pointer(tab("a"), "pointerdown", 10);
        pointer(window, "pointermove", 450, 180);
        expect([shade.classList.contains("shown"), shade.style.left, shade.style.width, shade.style.height]).toEqual([true, "300px", "300px", "300px"]);
        expect(indicator.classList.contains("shown")).toBe(false);
        pointer(window, "pointerup", 450, 180);

        pointer(tab("a"), "pointerdown", 10);
        pointer(window, "pointermove", 580, 180);
        expect([shade.style.left, shade.style.width]).toEqual(["450px", "150px"]);
        pointer(window, "pointerup", 580, 180);

        expect(dotnet.invokeMethodAsync.mock.calls).toEqual([["MoveTab", "a", "r", -1], ["SplitTab", "a", "r", "Right"]]);
    });

    it.each([
        ["Left", 20, 180, { left: "0px", top: "32px", width: "150px", height: "300px" }],
        ["Up", 150, 40, { left: "0px", top: "32px", width: "300px", height: "150px" }],
        ["Down", 150, 320, { left: "0px", top: "182px", width: "300px", height: "150px" }],
    ])("splits its own group on the %s edge", (side, x, y, box) => {
        setUp();

        pointer(tab("a"), "pointerdown", 10);
        pointer(window, "pointermove", x, y);
        expect({ left: shade.style.left, top: shade.style.top, width: shade.style.width, height: shade.style.height }).toEqual(box);
        pointer(window, "pointerup", x, y);

        expect(dotnet.invokeMethodAsync).toHaveBeenCalledWith("SplitTab", "a", "l", side);
    });

    it("does nothing over its own group's middle, a group's only tab over its own group, or outside every group", () => {
        setUp();

        pointer(tab("a"), "pointerdown", 10);
        pointer(window, "pointermove", 150, 180);
        expect(shade.classList.contains("shown")).toBe(false);
        pointer(window, "pointerup", 150, 180);

        pointer(tab("c"), "pointerdown", 310);
        pointer(window, "pointermove", 580, 180);
        expect(shade.classList.contains("shown")).toBe(false);
        pointer(window, "pointerup", 580, 180);

        pointer(tab("c"), "pointerdown", 310);
        pointer(window, "pointermove", 300, 390);
        pointer(window, "pointerup", 300, 390);

        expect(dotnet.invokeMethodAsync).not.toHaveBeenCalled();
    });

    it("leaves clicks, the tab buttons, and other mouse buttons alone", () => {
        setUp();

        pointer(tab("a"), "pointerdown", 10);
        pointer(window, "pointerup", 10);
        pointer(tab("a").querySelector("button"), "pointerdown", 10);
        pointer(window, "pointermove", 300);
        pointer(tab("a"), "pointerdown", 10, 10, 2);
        pointer(window, "pointermove", 300);
        pointer(window, "pointerup", 300);
        pointer(area, "pointerdown", 10, 380);
        pointer(window, "pointermove", 300);
        pointer(window, "pointerup", 300);

        expect(dotnet.invokeMethodAsync).not.toHaveBeenCalled();
    });

    it("drops nothing when the pointer is cancelled", () => {
        setUp();

        pointer(tab("a"), "pointerdown", 10);
        pointer(window, "pointermove", 450, 180);
        pointer(window, "pointercancel", 450, 180);
        pointer(window, "pointerup", 450, 180);
        pointer(window, "pointercancel", 450, 180);

        expect(dotnet.invokeMethodAsync).not.toHaveBeenCalled();
        expect(ghost()).toBeNull();
        expect(shade.classList.contains("shown")).toBe(false);
    });

    it("moves a divider as a fraction of the area, with the minimum size, once a frame and once more on release", () => {
        setUp();
        const line = area.querySelector(".group-divider");
        const down = new MouseEvent("pointerdown", { bubbles: true, cancelable: true, clientX: 300, button: 0 });

        line.dispatchEvent(down);
        pointer(window, "pointermove", 150, 50);
        pointer(window, "pointerup", 150, 50);

        expect(down.defaultPrevented).toBe(true);
        expect(line.setPointerCapture).toHaveBeenCalledOnce();
        expect(dotnet.invokeMethodAsync.mock.calls).toEqual([
            ["MoveDivider", "split", 0, 0.25, 0.1],
            ["MoveDivider", "split", 0, 0.25, 0.1],
        ]);
    });

    it("waits for the next frame while one is pending, and a column's divider follows the height", () => {
        let pending = null;
        vi.stubGlobal("requestAnimationFrame", callback => {
            pending = callback;
            return 7;
        });
        setUp();
        const line = area.querySelector(".group-divider");
        line.dataset.orientation = "Column";

        pointer(line, "pointerdown", 0, 200);
        pointer(window, "pointermove", 0, 100);
        pointer(window, "pointermove", 0, 300);
        expect(dotnet.invokeMethodAsync).not.toHaveBeenCalled();
        pending();
        expect(dotnet.invokeMethodAsync).toHaveBeenCalledWith("MoveDivider", "split", 0, 0.75, 0.15);

        pointer(window, "pointermove", 0, 100);
        pointer(window, "pointerup", 0, 100);
        expect(cancelAnimationFrame).toHaveBeenCalledWith(7);
        expect(dotnet.invokeMethodAsync).toHaveBeenLastCalledWith("MoveDivider", "split", 0, 0.25, 0.15);
        pending();
        expect(dotnet.invokeMethodAsync).toHaveBeenCalledTimes(2);
    });

    it("sends nothing for a divider released without moving, cancelled, or in an area with no size", () => {
        setUp();
        const line = area.querySelector(".group-divider");

        pointer(line, "pointerdown", 300);
        pointer(window, "pointerup", 300);
        pointer(line, "pointerdown", 300);
        pointer(window, "pointercancel", 300);
        giveBox(area, { left: 0, top: 0, width: 0, height: 0 });
        pointer(line, "pointerdown", 300);
        pointer(window, "pointermove", 100);
        pointer(window, "pointerup", 100);

        expect(dotnet.invokeMethodAsync).not.toHaveBeenCalled();
    });

    it("ends a drag in progress and stops listening when disposed", () => {
        const registration = setUp();

        pointer(tab("a"), "pointerdown", 10);
        pointer(window, "pointermove", 450, 180);
        registration.dispose();
        pointer(window, "pointerup", 450, 180);
        pointer(tab("a"), "pointerdown", 10);
        pointer(window, "pointermove", 450, 180);

        expect(ghost()).toBeNull();
        expect(shade.classList.contains("shown")).toBe(false);
        expect(dotnet.invokeMethodAsync).not.toHaveBeenCalled();
    });

    it("activates the pane focus moves into, but not when focus comes back from outside the page", () => {
        const registration = setUp();
        const pane = (id, ...fields) => {
            const element = document.createElement("div");
            element.className = "document-pane";
            element.dataset.tabId = id;
            element.append(...fields);
            area.append(element);
            return element;
        };
        const field = () => document.createElement("textarea");
        const [aEditor, aFind, cEditor] = [field(), field(), field()];
        pane("a", aEditor, aFind);
        pane("c", cEditor);
        const outside = field();
        area.append(outside);
        const focusIn = (target, relatedTarget) =>
            target.dispatchEvent(new FocusEvent("focusin", { bubbles: true, relatedTarget }));

        focusIn(cEditor, aEditor);
        focusIn(aEditor, null);
        focusIn(aFind, aEditor);
        focusIn(outside, cEditor);
        registration.dispose();
        focusIn(aEditor, cEditor);

        expect(dotnet.invokeMethodAsync.mock.calls).toEqual([["ActivatePane", "c"]]);
    });

    it("works with the default options", () => {
        area = document.createElement("div");
        giveBox(area, { left: 0, top: 0, width: 600, height: 400 });
        area.append(strip("l", ["a", "b"]));
        document.body.append(area);
        dotnet = fakeDotnet();
        registerGroupArea(area, document.createElement("div"), document.createElement("div"), dotnet);

        pointer(area.querySelector("#tab-a"), "pointerdown", 10);
        pointer(window, "pointermove", 260, 10);
        pointer(window, "pointerup", 260, 10);

        expect(dotnet.invokeMethodAsync).toHaveBeenCalledWith("MoveTab", "a", "l", 1);
    });
});
