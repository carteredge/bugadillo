import { afterEach, describe, expect, it, vi } from "vitest";
import { registerPreviewLinks, scrollTo, scrollToAnchor, scrollTopOf } from "../../wwwroot/preview.js";
import { fakeDotnet, mouse } from "./helpers.js";

function pane(html) {
    const element = document.createElement("div");
    element.innerHTML = `<article class="preview">${html}</article><a class="outside" href="x.md">x</a>`;
    document.body.append(element);
    return element;
}

afterEach(() => {
    document.body.innerHTML = "";
});

describe("registerPreviewLinks", () => {
    it("passes links to .NET instead of letting the page follow them", () => {
        const element = pane(`<p><a href="notes/a.md"><em>A</em></a></p>`);
        const dotnet = fakeDotnet();
        const registration = registerPreviewLinks(element, dotnet);

        const click = mouse(element.querySelector("em"), "click");

        expect(click.defaultPrevented).toBe(true);
        expect(dotnet.invokeMethodAsync).toHaveBeenCalledWith("FollowLink", "notes/a.md");
        registration.dispose();
    });

    it("ignores other buttons and clicks outside the preview", () => {
        const element = pane(`<a href="a.md">A</a><p>text</p>`);
        const dotnet = fakeDotnet();
        registerPreviewLinks(element, dotnet);

        const middle = mouse(element.querySelector("a"), "auxclick", { button: 1 });
        mouse(element.querySelector("p"), "click");
        const outside = mouse(element.querySelector(".outside"), "click");

        expect(middle.defaultPrevented).toBe(true);
        expect(outside.defaultPrevented).toBe(false);
        expect(dotnet.invokeMethodAsync).not.toHaveBeenCalled();
    });

    it("scrolls to an element of the preview itself, and asks .NET only when there's none", () => {
        const element = pane(`<a href="#fn%3A1">1</a><a href="#missing">m</a><p id="fn:1">note</p>`);
        const target = element.querySelector("#fn\\:1");
        target.scrollIntoView = vi.fn();
        const dotnet = fakeDotnet();
        registerPreviewLinks(element, dotnet);

        mouse(element.querySelector('a[href="#fn%3A1"]'), "click");
        mouse(element.querySelector('a[href="#missing"]'), "click");

        expect(target.scrollIntoView).toHaveBeenCalledWith({ block: "start" });
        expect(dotnet.invokeMethodAsync).toHaveBeenCalledTimes(1);
        expect(dotnet.invokeMethodAsync).toHaveBeenCalledWith("FollowLink", "#missing");
    });

    it("stops listening when disposed", () => {
        const element = pane(`<a href="a.md">A</a>`);
        const dotnet = fakeDotnet();
        registerPreviewLinks(element, dotnet).dispose();

        mouse(element.querySelector("a"), "click");
        mouse(element.querySelector("a"), "auxclick", { button: 1 });

        expect(dotnet.invokeMethodAsync).not.toHaveBeenCalled();
    });
});

describe("scrollToAnchor", () => {
    it("reads anchors that aren't valid escapes as written", () => {
        const element = pane(`<h2 id="100%">Full</h2>`);
        const heading = element.querySelector("h2");
        heading.scrollIntoView = vi.fn();

        expect(scrollToAnchor(element.querySelector(".preview"), "100%")).toBe(true);
        expect(heading.scrollIntoView).toHaveBeenCalled();
        expect(scrollToAnchor(null, "x")).toBe(false);
    });
});

describe("scrollTopOf and scrollTo", () => {
    it("read and set how far an element is scrolled", () => {
        const element = document.createElement("article");

        scrollTo(element, 120);

        expect(scrollTopOf(element)).toBe(120);
    });

    it("report the position a preview last showed once its tab is hidden", () => {
        const element = pane("<p>text</p>");
        const preview = element.querySelector(".preview");
        const registration = registerPreviewLinks(element, fakeDotnet());
        const shown = vi.spyOn(preview, "getClientRects").mockReturnValue([{}]);

        preview.scrollTop = 300;
        preview.dispatchEvent(new Event("scroll"));
        expect(scrollTopOf(preview)).toBe(300);

        shown.mockReturnValue([]);
        preview.scrollTop = 0;
        preview.dispatchEvent(new Event("scroll"));
        expect(scrollTopOf(preview)).toBe(300);

        registration.dispose();
        shown.mockReturnValue([{}]);
        preview.scrollTop = 50;
        preview.dispatchEvent(new Event("scroll"));
        shown.mockReturnValue([]);
        expect(scrollTopOf(preview)).toBe(300);
    });

    it("read a hidden preview that was never scrolled as it is", () => {
        expect(scrollTopOf(document.createElement("article"))).toBe(0);
    });
});
