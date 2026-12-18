import { checkedRanges } from "./checkedRanges.js";

// Misspelled words get a wavy underline. C# decides what's misspelled (SpellChecker).
export function spellcheck(check, delay) {
    return checkedRanges({ check, delay, className: "bd-misspelled", color: "var(--misspelling-underline)" });
}
