using Bugadillo.Core.Dialogs;
using Bugadillo.Core.Documents;
using Bugadillo.Core.Files;
using Bugadillo.Core.Markdown;
using Bugadillo.Core.Menus;
using Bugadillo.Core.Settings;
using Bugadillo.Core.Tabs;
using Microsoft.Extensions.DependencyInjection;

namespace Bugadillo.UI.Tests;

public sealed class MarkdownEditorTests : UiTestContext
{
    private const string EditorModule = "./_content/Bugadillo.UI/editor.js";

    private BunitJSModuleInterop editorObject = null!;
    private Tab tab = null!;

    private IRenderedComponent<MarkdownEditor> RenderEditor(TableCellSeparator separator = TableCellSeparator.Space)
    {
        var module = JSInterop.SetupModule(EditorModule);
        module.Mode = JSRuntimeMode.Loose;
        editorObject = module.SetupModule(invocation => invocation.Identifier == "createEditor");
        editorObject.Mode = JSRuntimeMode.Loose;
        tab = NewNoteTab("text");
        return Render<MarkdownEditor>(parameters => parameters
            .Add(editor => editor.Tab, tab)
            .Add(editor => editor.TableCellSeparator, separator));
    }

    private async Task<Task<SelectionEdit?>> StartAsync(IRenderedComponent<MarkdownEditor> editor, Func<MarkdownEditor, Task<SelectionEdit?>> call)
    {
        Task<SelectionEdit?> result = null!;
        await editor.InvokeAsync(() => { result = call(editor.Instance); });
        return result;
    }

    [Fact]
    public void CreatesTheEditorWithItsSettings()
    {
        RenderEditor();

        var creation = JSInterop.Invocations.Single(invocation => invocation.Identifier == "createEditor");
        Assert.Equal("text", creation.Arguments[1]);
    }

    [Fact]
    public void CreatesTheEditor_OnTheNotesSharedText_NamedForItsTab()
    {
        RenderEditor();

        var creation = JSInterop.Invocations.Single(invocation => invocation.Identifier == "createEditor");
        var options = creation.Arguments[3]!;
        Assert.Equal(tab.Id, options.GetType().GetProperty("clientId")!.GetValue(options));
        Assert.Equal(1, options.GetType().GetProperty("version")!.GetValue(options));
    }

    [Fact]
    public async Task PushesAndPullsThroughTheSharedText_AndPullsWhenOthersChangeIt()
    {
        var editor = RenderEditor();
        editor.WaitForAssertion(() => Assert.True(editor.Instance.IsReady));
        var note = tab.Document!;
        var update = new TextUpdate(tab.Id, ChangeSetJson.ReplaceAll(4, "typed"));

        Assert.False(editor.Instance.PushUpdates(0, [update]));
        Assert.True(editor.Instance.PushUpdates(1, [update]));
        Assert.Equal("typed", note.Text.Text);
        Assert.Equal(tab.Id, editor.Instance.PullUpdates(1).Single().ClientId);
        Assert.True(note.IsDirty);

        await editor.InvokeAsync(() => note.Text.Load("from disk"));
        editor.WaitForAssertion(() => Assert.Contains(editorObject.Invocations, invocation => invocation.Identifier == "pullUpdates"));
        Assert.Equal("from disk", note.Text.Text);
    }

    [Fact]
    public async Task InsertsDroppedLinks_AtTheDropPoint()
    {
        var editor = RenderEditor();
        editor.WaitForAssertion(() => Assert.True(editor.Instance.IsReady));

        await editor.InvokeAsync(() => editor.Instance.InsertAtDropAsync("[a](a)"));

        Assert.Contains(editorObject.Invocations, invocation => invocation.Identifier == "insertAtDrop");
    }
    [Fact]
    public void TurnsDroppedWebAddressesIntoLinks()
    {
        var editor = RenderEditor();

        Assert.Equal("[Example](https://example.com/)", editor.Instance.WebAddressDropped("https://example.com/", null, "Example"));
        Assert.Null(editor.Instance.WebAddressDropped("ms-settings:display", null, null));
    }

    [Fact]
    public async Task SuggestsLinks_AndFindsBrokenOnes_ForItsNote()
    {
        var module = JSInterop.SetupModule(EditorModule);
        module.Mode = JSRuntimeMode.Loose;
        await File.WriteAllTextAsync(UserFolder.File("other.md"), "# Other\n\n## Part\n");
        tab = await OpenNoteTabAsync("note.md", "# Note");
        var editor = Render<MarkdownEditor>(parameters => parameters.Add(editor => editor.Tab, tab)).Instance;

        Assert.Contains(new NoteSuggestion("Other", "other.md", "other.md"), await editor.SuggestNotes());
        Assert.Equal("other.md#part", (await editor.SuggestHeadingsByName("", "other"))[1].Link);
        Assert.Equal("other.md#part", (await editor.SuggestHeadingsByLink("", "other.md"))[1].Link);
        Assert.Equal([new TextRange(0, 12)], await editor.FindBrokenLinks("[x](gone.md) [y](other.md#part)"));

        var options = JSInterop.Invocations.Single(invocation => invocation.Identifier == "createEditor").Arguments[3]!;
        Assert.Equal(1000, options.GetType().GetProperty("brokenLinkDelay")!.GetValue(options));
    }

    [Fact]
    public async Task APlainTextFile_IsEditedInPlainMode_WithoutTheCommentKey()
    {
        var module = JSInterop.SetupModule(EditorModule);
        module.Mode = JSRuntimeMode.Loose;
        tab = await OpenNoteTabAsync("list.txt", "plain");

        Render<MarkdownEditor>(parameters => parameters.Add(editor => editor.Tab, tab));

        var options = JSInterop.Invocations.Single(invocation => invocation.Identifier == "createEditor").Arguments[3]!;
        Assert.Equal(true, options.GetType().GetProperty("plain")!.GetValue(options));
        var shortcuts = (IReadOnlyList<Core.Keyboard.ShortcutBinding>)options.GetType().GetProperty("shortcuts")!.GetValue(options)!;
        Assert.DoesNotContain(shortcuts, binding => binding.Command == Core.Keyboard.Commands.ToggleComment);
    }

    [Fact]
    public void StartsWithTheRememberedWordWrap()
    {
        Services.GetRequiredService<Core.Settings.UserData>().Settings.Set(Core.Settings.UserData.WordWrapKey, "false");

        RenderEditor();

        var options = JSInterop.Invocations.Single(invocation => invocation.Identifier == "createEditor").Arguments[3]!;
        Assert.Equal(false, options.GetType().GetProperty("wordWrap")!.GetValue(options));
    }

    [Fact]
    public async Task RunsCommandsAndReportsItsState()
    {
        var editor = RenderEditor();
        editorObject.Setup<bool>("runCommand", _ => true).SetResult(true);
        editorObject.Setup<EditorSnapshot>("snapshot").SetResult(new EditorSnapshot("a", 0, 1, 1, 0, true));

        Assert.True(await editor.Instance.RunCommandAsync("undo"));
        Assert.Equal(1, (await editor.Instance.SnapshotAsync())!.UndoDepth);
    }

    [Fact]
    public async Task TextCommands_UseTheCoreRules()
    {
        var editor = RenderEditor().Instance;

        Assert.Equal("<!-- b -->", editor.Comment("a b", 2, 3)!.Edit.Insert);
        Assert.Null(editor.Uncomment("a b", 2, 3));
        Assert.Equal("a\n\nb", (await editor.Sort("b\n\na", 0, 0, descending: false))!.Edit.ApplyTo("b\n\na"));
        Assert.Equal("> a", editor.AddBlockquote("a", 0, 0).Edit.ApplyTo("a"));
    }

    [Fact]
    public async Task Sort_WithMixedBlocks_AsksHowToSort()
    {
        const string text = "plain\n\n- b\n- a\n\n| h |\n|---|\n| y |\n| x |";
        var editor = RenderEditor();

        var result = await StartAsync(editor, instance => instance.Sort(text, 0, 0, descending: false));
        Assert.Equal(["List Items", "Table Rows"], Dialogs.Current!.CheckboxFields.Select(checkbox => checkbox.Label));
        Dialogs.Complete("inPlace");

        Assert.Equal("plain\n\n- a\n- b\n\n| h |\n|---|\n| y |\n| x |", (await result)!.Edit.ApplyTo(text));
    }

    [Fact]
    public async Task Sort_WithMixedBlocks_FollowsTheChosenArrangementAndCheckboxes()
    {
        const string text = "plain\n\n- b\n- a";
        var editor = RenderEditor();

        var result = await StartAsync(editor, instance => instance.Sort(text, 0, 0, descending: false));
        Dialogs.Complete("byFirstLine", checks: new Dictionary<string, bool> { ["listItems"] = false });

        Assert.Equal("- b\n- a\n\nplain", (await result)!.Edit.ApplyTo(text));
    }

    [Fact]
    public async Task Sort_CanceledDialog_ChangesNothing()
    {
        var editor = RenderEditor();

        var result = await StartAsync(editor, instance => instance.Sort("plain\n\n- b\n- a", 0, 0, descending: false));
        Dialogs.Cancel();

        Assert.Null(await result);
    }

    [Fact]
    public async Task SortList_OutsideAList_DoesNothing() =>
        Assert.Null(await RenderEditor().Instance.SortList("b\n\na", 0, 0, descending: false, levels: null));

    [Fact]
    public async Task ClearFormatting_WithoutFootnotes_ClearsDirectly()
    {
        var editor = RenderEditor();

        var result = await editor.Instance.ClearFormatting("**a**", 0, 5);

        Assert.Equal("a", result!.Edit.ApplyTo("**a**"));
    }

    [Fact]
    public async Task ClearFormatting_WithFootnotes_AsksWhatToDo()
    {
        const string text = "A[^1] **b**\n\n[^1]: n";
        var editor = RenderEditor();

        var result = await StartAsync(editor, instance => instance.ClearFormatting(text, 0, 11));
        Assert.Same(EditingDialogs.FootnotesInSelection, Dialogs.Current);
        Dialogs.Complete("remove");

        Assert.Equal("A b\n\n[^1]: n", (await result)!.Edit.ApplyTo(text));
    }

    [Fact]
    public async Task ClearFormatting_CanceledDialog_ChangesNothing()
    {
        var editor = RenderEditor();

        var result = await StartAsync(editor, instance => instance.ClearFormatting("A[^1]\n\n[^1]: n", 0, 5));
        Dialogs.Cancel();

        Assert.Null(await result);
    }

    [Fact]
    public async Task ClearFormatting_UsesTheTableCellSeparator()
    {
        const string table = "| a | b |\n|---|---|";
        var editor = RenderEditor(TableCellSeparator.Tab);

        var result = await editor.Instance.ClearFormatting(table, 3, 4);

        Assert.Equal("a\tb", result!.Edit.ApplyTo(table));
    }

    [Fact]
    public async Task InsertTable_WithASize_InsertsDirectly()
    {
        var editor = RenderEditor();

        var result = await editor.Instance.InsertTable("", 0, 0, 1, 2);

        Assert.Equal(MarkdownTables.Create(1, 2), result!.Edit.Insert);
        Assert.Null(Dialogs.Current);
    }

    [Fact]
    public async Task InsertTable_WithoutASize_AsksForOne()
    {
        Settings.TableSizeLimit = 5;
        var editor = RenderEditor();

        var result = await StartAsync(editor, instance => instance.InsertTable("", 0, 0, null, null));
        Assert.Equal(5, Dialogs.Current!.NumberFields[0].Maximum);
        Dialogs.Complete("insert", new Dictionary<string, int> { [EditingDialogs.Rows] = 2, [EditingDialogs.Columns] = 1 });

        Assert.Equal(MarkdownTables.Create(2, 1), (await result)!.Edit.Insert);
    }

    [Fact]
    public async Task InsertTable_CanceledDialog_InsertsNothing()
    {
        var editor = RenderEditor();

        var result = await StartAsync(editor, instance => instance.InsertTable("", 0, 0, null, null));
        Dialogs.Cancel();

        Assert.Null(await result);
    }

    [Fact]
    public async Task SortList_SortsTheListAroundTheCursor()
    {
        const string text = "z\ny\n\n- b\n  - b2\n  - b1\n- a";
        var editor = RenderEditor().Instance;

        Assert.Equal("z\ny\n\n- a\n- b\n  - b2\n  - b1", (await editor.SortList(text, 6, 6, descending: false, levels: 1))!.Edit.ApplyTo(text));
        Assert.Equal("z\ny\n\n- a\n- b\n  - b1\n  - b2", (await editor.SortList(text, 6, 6, descending: false, levels: null))!.Edit.ApplyTo(text));
    }

    [Fact]
    public async Task SortListCustom_AsksForTheLevelsAndDirection()
    {
        const string text = "- a\n  - a1\n  - a2\n- b";
        var editor = RenderEditor();

        var result = await StartAsync(editor, instance => instance.SortListCustom(text, 0, 0));
        Assert.Equal(2, Dialogs.Current!.NumberFields[0].Maximum);
        Dialogs.Complete("descending", new Dictionary<string, int> { [EditingDialogs.Levels] = 1 });

        Assert.Equal("- b\n- a\n  - a1\n  - a2", (await result)!.Edit.ApplyTo(text));
    }

    [Fact]
    public async Task SortListCustom_SortsTheChosenLevels()
    {
        const string text = "- a\n  - a2\n    - y\n    - x\n  - a1";
        var editor = RenderEditor();

        var result = await StartAsync(editor, instance => instance.SortListCustom(text, 0, 0));
        Dialogs.Complete("ascending", new Dictionary<string, int> { [EditingDialogs.Levels] = 2 });

        Assert.Equal("- a\n  - a1\n  - a2\n    - y\n    - x", (await result)!.Edit.ApplyTo(text));
    }

    [Fact]
    public async Task SortListCustom_CanceledDialog_ChangesNothing()
    {
        var editor = RenderEditor();

        var result = await StartAsync(editor, instance => instance.SortListCustom("- b\n- a", 0, 0));
        Dialogs.Cancel();

        Assert.Null(await result);
    }

    [Fact]
    public async Task SortListCustom_OutsideAList_AsksNothing()
    {
        var editor = RenderEditor();

        Assert.Null(await editor.Instance.SortListCustom("b\na", 0, 0));
        Assert.Null(Dialogs.Current);
    }

    [Fact]
    public async Task OpenContextMenu_ShowsTheEditorsMenuForWhereTheCursorIs()
    {
        var editor = RenderEditor();
        editorObject.Setup<EditorSnapshot>("snapshot").SetResult(new EditorSnapshot("text\n- item", 7, 7, 0, 0, true));

        await editor.InvokeAsync(() => editor.Instance.OpenContextMenu(5, 6, fromKeyboard: false));

        var labels = editor.FindAll(".menu-label").Select(label => label.TextContent).ToList();
        Assert.Equal("Undo", labels[0]);
        Assert.Contains("Sort", labels);
        Assert.Equal("true", editor.FindAll(".menu-item").First().GetAttribute("aria-disabled"));

        editor.FindAll(".menu-item").Single(item => item.TextContent.Contains("Sort")).MouseMove();
        Assert.Contains("Shallow Sort", editor.Find(".menu-popup.submenu").TextContent);
    }

    [Fact]
    public async Task OpenContextMenu_RunsTheChosenCommandInTheEditor()
    {
        var editor = RenderEditor();
        editorObject.Setup<EditorSnapshot>("snapshot").SetResult(new EditorSnapshot("text", 0, 0, 0, 0, true));
        await editor.InvokeAsync(() => editor.Instance.OpenContextMenu(5, 6, fromKeyboard: false));

        editor.FindAll(".menu-item").Single(item => item.TextContent.Contains("Select All")).Click();

        Assert.Contains(JSInterop.Invocations, invocation => invocation.Identifier == "runCommand" && (string)invocation.Arguments[0]! == "selectAll");
    }

    [Fact]
    public async Task CheckSpelling_ReturnsTheMisspelledRanges()
    {
        var editor = RenderEditor().Instance;

        Assert.Equal([new TextRange(4, 7)], await editor.CheckSpelling("Fix teh word"));
    }

    private async Task<IRenderedComponent<MarkdownEditor>> OpenOnMisspellingAsync(string text, int from, int to)
    {
        var editor = RenderEditor();
        editorObject.Setup<EditorSnapshot>("snapshot").SetResult(new EditorSnapshot(text, from, to, 0, 0, true));
        editorObject.Setup<bool>("applyEdit", _ => true).SetResult(true);
        await editor.InvokeAsync(() => editor.Instance.OpenContextMenu(5, 6, fromKeyboard: false));
        return editor;
    }

    private static void Choose(IRenderedComponent<MarkdownEditor> editor, string label) =>
        editor.FindAll(".menu-item").Single(item => item.QuerySelector(".menu-label")!.TextContent == label).Click();

    [Fact]
    public async Task OpenContextMenu_OnAMisspelling_ReplacesItWithTheChosenSuggestion()
    {
        var editor = await OpenOnMisspellingAsync("Fix teh word", 5, 5);

        Assert.Equal("the", editor.FindAll(".menu-label")[0].TextContent);
        Choose(editor, "the");

        var apply = Assert.Single(editorObject.Invocations, invocation => invocation.Identifier == "applyEdit");
        Assert.Equal(new TextEdit(4, 7, "the", Cursor: 7), apply.Arguments[0]);
        Assert.Equal("Fix teh word", apply.Arguments[1]);
    }

    [Fact]
    public async Task AddToDictionary_SavesTheWord_AndRechecks()
    {
        var editor = await OpenOnMisspellingAsync("Zorblat", 0, 7);

        Assert.DoesNotContain(editor.FindAll(".menu-label"), label => label.TextContent == "Add to Project Dictionary");
        Choose(editor, "Add to Dictionary");

        editor.WaitForAssertion(() => Assert.Equal("Zorblat\n", File.ReadAllText(Path.Combine(UserFolder.Path, "dictionary.txt"))));
        Assert.Empty(await editor.Instance.CheckSpelling("Zorblat"));
        editor.WaitForAssertion(() => Assert.Single(editorObject.Invocations, invocation => invocation.Identifier == "recheckSpelling"));
    }

    [Fact]
    public async Task IgnoreAll_StopsFlaggingTheWord_AndRechecks()
    {
        var editor = await OpenOnMisspellingAsync("Quixly", 3, 3);

        Choose(editor, "Ignore All");

        Assert.Empty(await editor.Instance.CheckSpelling("Quixly"));
        editor.WaitForAssertion(() => Assert.Single(editorObject.Invocations, invocation => invocation.Identifier == "recheckSpelling"));
    }

    [Fact]
    public async Task OpenContextMenu_WithASelectionElsewhere_HasNoSpellingItems()
    {
        var editor = await OpenOnMisspellingAsync("Fix teh word", 0, 7);

        Assert.Equal("Undo", editor.FindAll(".menu-label")[0].TextContent);
        Choose(editor, "Select All");
        Assert.Contains(JSInterop.Invocations, invocation => invocation.Identifier == "runCommand" && (string)invocation.Arguments[0]! == "selectAll");
    }

    [Fact]
    public async Task OpenContextMenu_OnAMisspelling_StillRunsEditCommands()
    {
        var editor = await OpenOnMisspellingAsync("Fix teh word", 5, 5);

        Choose(editor, "Select All");

        Assert.Contains(JSInterop.Invocations, invocation => invocation.Identifier == "runCommand" && (string)invocation.Arguments[0]! == "selectAll");
    }

    [Fact]
    public async Task ASpellingSettingChange_RechecksTheNote_ButOtherChangesDont()
    {
        var editor = RenderEditor();
        editor.WaitForAssertion(() => Assert.Contains(JSInterop.Invocations, invocation => invocation.Identifier == "createEditor"));

        int Rechecks() => editorObject.Invocations.Count(invocation => invocation.Identifier == "recheckSpelling");

        await editor.InvokeAsync(() => Type(tab.Document!, "edited"));
        await editor.InvokeAsync(Workspace.ToggleAutoSaveAsync);
        Assert.Equal(0, Rechecks());

        Services.GetRequiredService<UserData>().Settings.Set(SettingDefinitions.SpellcheckSkipAllCaps, "true");
        await editor.InvokeAsync(tab.Document!.ApplySettings);

        editor.WaitForAssertion(() => Assert.Equal(1, Rechecks()));
    }

    [Fact]
    public async Task OpenContextMenu_WithoutAnEditorSnapshot_DoesNothing()
    {
        var editor = RenderEditor();
        editorObject.Setup<EditorSnapshot>("snapshot").SetResult(null!);

        await editor.InvokeAsync(() => editor.Instance.OpenContextMenu(5, 6, fromKeyboard: false));

        Assert.Empty(editor.FindAll(".menu-popup"));
    }

    [Fact]
    public async Task Clipboard_GoesThroughTheHost()
    {
        var editor = RenderEditor().Instance;

        await editor.SetClipboardText("copied");

        Assert.Equal("copied", Clipboard.Text);
        Assert.Equal("copied", await editor.GetClipboardText());
    }
}
