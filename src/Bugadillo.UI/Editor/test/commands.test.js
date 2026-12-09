import { describe, expect, it } from "vitest";
import { editorCommands } from "../src/commands.js";
import { createView, fakeDotnet, select, settle } from "./helpers.js";

// The command names the C# Commands class gives the editor, from shortcuts and menus.
const csharpEditorCommands = [
    "undo", "redo", "selectAll", "moveLinesUp", "moveLinesDown", "cut", "copy", "paste",
    "toggleComment", "comment", "uncomment", "clearFormatting", "sortAscending", "sortDescending",
    "sortListShallowAscending", "sortListShallowDescending", "sortListDeepAscending", "sortListDeepDescending", "sortListCustom",
    "insertBlockquote", "insertTable", "insertFootnote", "find", "replace", "findNext", "findPrevious", "toggleWordWrap",
];

describe("editorCommands", () => {
    it("has a command for every editor command name", () => {
        expect(Object.keys(editorCommands(fakeDotnet())).sort()).toEqual([...csharpEditorCommands].sort());
    });

    it.each([
        ["comment", "Comment", []],
        ["uncomment", "Uncomment", []],
        ["toggleComment", "ToggleComment", []],
        ["clearFormatting", "ClearFormatting", []],
        ["sortAscending", "Sort", [false]],
        ["sortDescending", "Sort", [true]],
        ["sortListShallowAscending", "SortList", [false, 1]],
        ["sortListShallowDescending", "SortList", [true, 1]],
        ["sortListDeepAscending", "SortList", [false, null]],
        ["sortListDeepDescending", "SortList", [true, null]],
        ["sortListCustom", "SortListCustom", []],
        ["insertBlockquote", "AddBlockquote", []],
    ])("%s asks C# for the edit with %s", async (name, method, extraArgs) => {
        const dotnet = fakeDotnet();
        const view = createView("text");
        select(view, 1, 3);

        expect(editorCommands(dotnet)[name](view)).toBe(true);
        await settle();

        expect(dotnet.invokeMethodAsync).toHaveBeenCalledWith(method, "text", 1, 3, ...extraArgs);
    });

    it("inserts a table of the size given, or leaves the size to C#", async () => {
        const dotnet = fakeDotnet();
        const commands = editorCommands(dotnet);
        const view = createView("text");

        commands.insertTable(view, { rows: 2, columns: 4 });
        commands.insertTable(view);
        await settle();

        expect(dotnet.invokeMethodAsync).toHaveBeenCalledWith("InsertTable", "text", 0, 0, 2, 4);
        expect(dotnet.invokeMethodAsync).toHaveBeenCalledWith("InsertTable", "text", 0, 0, null, null);
    });

    it("inserts a footnote at the end of the selection", async () => {
        const dotnet = fakeDotnet();
        const view = createView("some text");
        select(view, 0, 4);

        expect(editorCommands(dotnet).insertFootnote(view)).toBe(true);
        await settle();

        expect(dotnet.invokeMethodAsync).toHaveBeenCalledWith("InsertFootnote", "some text", 4, 4);
    });
});
