import { afterEach, vi } from "vitest";

// jsdom has no layout engine. CodeMirror measures text through ranges, so these return empty measurements
// instead of throwing; tests that need positions from coordinates stub the view's own methods.
Range.prototype.getClientRects ??= () => [];
Range.prototype.getBoundingClientRect ??= () => new DOMRect();

afterEach(() => {
    vi.restoreAllMocks();
    vi.useRealTimers();
    document.body.innerHTML = "";
});
