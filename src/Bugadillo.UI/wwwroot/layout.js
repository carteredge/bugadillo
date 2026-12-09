// Lays a row's items out on one line while they all fit, and one per line otherwise, never splitting them part
// way. The row's items must not shrink or wrap, so that a row too wide for its box overflows it.
export function keepOnOneLine(row) {
    const fit = () => {
        row.classList.remove("stacked");
        row.classList.toggle("stacked", row.scrollWidth > row.clientWidth);
    };
    fit();
    window.addEventListener("resize", fit);
    return { dispose: () => window.removeEventListener("resize", fit) };
}
