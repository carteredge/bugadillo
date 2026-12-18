import { checkedRanges } from "./checkedRanges.js";

// Links to files, folders, or headings that don't exist get a wavy underline. C# decides which are broken
// (BrokenLinks). Other files can be created, deleted, or renamed while the note is open, so the note is checked again
// whenever the editor gets focus.
export function brokenLinks(check, delay) {
    return checkedRanges({ check, delay, className: "bd-broken-link", color: "var(--broken-link-underline)", recheckOnFocus: true });
}
