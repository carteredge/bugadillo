import { Strikethrough, Subscript, Superscript, TaskList } from "@lezer/markdown";
import { HighlightStyle } from "@codemirror/language";
import { Tag, tags } from "@lezer/highlight";

const highlightTag = Tag.define();
const equalsSign = 61;
const highlightDelimiter = { resolve: "Highlight", mark: "HighlightMark" };

// ==text==, parsed the same way the built-in Strikethrough parses ~~text~~.
const Highlight = {
    defineNodes: [
        { name: "Highlight", style: highlightTag },
        { name: "HighlightMark", style: tags.processingInstruction },
    ],
    parseInline: [
        {
            name: "Highlight",
            parse(context, next, position) {
                const isOpening = next === equalsSign && context.char(position + 1) === equalsSign;
                if (!isOpening || context.char(position + 2) === equalsSign) {
                    return -1;
                }

                const before = context.slice(position - 1, position);
                const after = context.slice(position + 2, position + 3);
                const canOpen = after.length > 0 && !/\s/.test(after);
                const canClose = before.length > 0 && !/\s/.test(before);
                return context.addDelimiter(highlightDelimiter, position, position + 2, canOpen, canClose);
            },
            after: "Emphasis",
        },
    ],
};

export const markdownExtensions = [Strikethrough, Subscript, Superscript, TaskList, Highlight];

export const extraSyntaxHighlighting = HighlightStyle.define([
    { tag: highlightTag, backgroundColor: "var(--highlight-background)" },
    { tag: tags.strikethrough, textDecoration: "line-through" },
]);
