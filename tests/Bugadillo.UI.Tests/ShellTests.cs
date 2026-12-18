using Bugadillo.Core.Display;
using Bugadillo.Core.Hosting;
using Bugadillo.Core.Keyboard;
using Bugadillo.Core.Menus;
using Bugadillo.Core.Sessions;
using Bugadillo.Core.Tabs;
using Bugadillo.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;

namespace Bugadillo.UI.Tests;

public sealed class ShellTests : UiTestContext
{
    private readonly BunitJSModuleInterop editorObject;

    public ShellTests()
    {
        var module = JSInterop.SetupModule("./_content/Bugadillo.UI/editor.js");
        module.Mode = JSRuntimeMode.Loose;
        editorObject = module.SetupModule(invocation => invocation.Identifier == "createEditor");
        editorObject.Mode = JSRuntimeMode.Loose;
        editorObject.Setup<string>("getText").SetResult("# Title");
        editorObject.Setup<EditorSnapshot>("snapshot").SetResult(new EditorSnapshot("<!-- a -->", 5, 6, 0, 0, true));
    }

    private IEnumerable<JSRuntimeInvocation> EditorCommands() =>
        editorObject.Invocations.Where(invocation => invocation.Identifier == "runCommand");

    // The shell starts on a new-tab page; most tests need a note's editor.
    private async Task<IRenderedComponent<Shell>> RenderWithNoteAsync()
    {
        var shell = Render<Shell>();
        await RunAsync(shell, Commands.NewNote);
        shell.WaitForAssertion(() => Assert.Contains(JSInterop.Invocations, invocation => invocation.Identifier == "createEditor"));
        return shell;
    }

    [Fact]
    public async Task WindowCommands_RunInTheApp()
    {
        var shell = Render<Shell>();

        await shell.InvokeAsync(() => shell.Instance.RunCommand(Commands.ZoomIn));
        await shell.InvokeAsync(() => shell.Instance.RunCommand(Commands.Exit));

        Assert.Equal(110, Services.GetRequiredService<DocumentZoom>().Percent);
        Assert.True(Lifetime.Exited);
        Assert.Empty(EditorCommands());
    }

    [Fact]
    public async Task StatusBar_CanBeHidden()
    {
        var shell = Render<Shell>();
        Assert.Single(shell.FindAll("footer.status-bar"));

        await shell.InvokeAsync(() => shell.Instance.RunCommand(Commands.ToggleStatusBar));

        shell.WaitForAssertion(() => Assert.Empty(shell.FindAll("footer.status-bar")));
    }

    [Fact]
    public async Task EditorCommands_GoToTheEditorWithTheirArguments()
    {
        var shell = await RenderWithNoteAsync();

        await shell.InvokeAsync(() => shell.Instance.RunCommandAsync(new CommandRequest(Commands.InsertTable, new TableSize(2, 3))));

        var invocation = Assert.Single(EditorCommands());
        Assert.Equal(Commands.InsertTable, invocation.Arguments[0]);
        Assert.Equal(new TableSize(2, 3), invocation.Arguments[1]);
    }

    [Fact]
    public async Task TogglePreview_ShowsThePreviewAndStopsEditorCommands()
    {
        var shell = await RenderWithNoteAsync();

        await shell.InvokeAsync(() => shell.Instance.RunCommand(Commands.TogglePreview));

        shell.WaitForAssertion(() => Assert.Contains("<h1", shell.Find("article.preview").InnerHtml));
        Assert.Equal("true", shell.Find("button[aria-label='Toggle Preview']").GetAttribute("aria-pressed"));
        await shell.InvokeAsync(() => shell.Instance.RunCommand(Commands.Undo));
        Assert.Empty(EditorCommands());
    }

    [Fact]
    public async Task TogglePreviewAgain_ReturnsToTheEditor()
    {
        var shell = await RenderWithNoteAsync();
        await shell.InvokeAsync(() => shell.Instance.RunCommand(Commands.TogglePreview));

        await shell.InvokeAsync(() => shell.Instance.RunCommand(Commands.TogglePreview));

        shell.WaitForAssertion(() => Assert.Empty(shell.FindAll("article.preview")));
        Assert.Contains(editorObject.Invocations, invocation => invocation.Identifier == "remeasure");
        Assert.Contains(editorObject.Invocations, invocation => invocation.Identifier == "focus");
    }

    [Fact]
    public async Task Menus_AskTheEditorForItsState()
    {
        var shell = await RenderWithNoteAsync();

        shell.FindAll(".menu-bar-item")[1].Click();

        Assert.Contains(editorObject.Invocations, invocation => invocation.Identifier == "snapshot");
        var uncomment = shell.FindAll(".menu-item").Single(item => item.QuerySelector(".menu-label")!.TextContent == "Uncomment");
        Assert.Null(uncomment.GetAttribute("aria-disabled"));
    }

    [Fact]
    public void MenuCommands_RunThroughTheShell()
    {
        var shell = Render<Shell>();
        shell.FindAll(".menu-bar-item")[3].Click();

        shell.FindAll(".menu-item").Single(item => item.QuerySelector(".menu-label")!.TextContent == "Zoom In").Click();

        Assert.Equal(110, Services.GetRequiredService<DocumentZoom>().Percent);
    }

    [Fact]
    public async Task ToolbarCommands_RunThroughTheShell()
    {
        var shell = await RenderWithNoteAsync();

        shell.Find("button[aria-label='Insert Footnote']").Click();

        Assert.Equal(Commands.InsertFootnote, Assert.Single(EditorCommands()).Arguments[0]);
    }

    [Fact]
    public async Task ZoomChanges_RemeasureTheEditor()
    {
        var shell = await RenderWithNoteAsync();

        await shell.InvokeAsync(() => shell.Instance.RunCommand(Commands.ZoomOut));

        shell.WaitForAssertion(() => Assert.Contains(editorObject.Invocations, invocation => invocation.Identifier == "remeasure"));
        Assert.Contains("--document-zoom: 0.9", shell.Find(".document-body").GetAttribute("style"));
    }

    [Fact]
    public async Task Disposing_ReleasesTheShortcuts()
    {
        Render<Shell>();

        await DisposeComponentsAsync();

        Assert.Contains(JSInterop.Invocations, invocation => invocation.Identifier == "dispose");
        Assert.Null(Record.Exception(Layout.ToggleStatusBar));
    }

    private Task RunAsync(IRenderedComponent<Shell> shell, string command, object? arguments = null) =>
        shell.InvokeAsync(() => shell.Instance.RunCommandAsync(new CommandRequest(command, arguments)));

    [Fact]
    public async Task FolderCommands_OpenRecentAndCloseTheWindowsFolder()
    {
        var shell = Render<Shell>();
        var project = UserFolder.File("Project");
        Directory.CreateDirectory(project);
        FileDialogs.FolderAnswers.Enqueue(project);

        await RunAsync(shell, Commands.OpenProject);
        Assert.Equal(project, Workspace.ProjectRoot);
        shell.WaitForAssertion(() => Assert.Equal("Project", shell.Find(".explorer-title").TextContent));

        await RunAsync(shell, Commands.CloseProject);
        Assert.Null(Workspace.ProjectRoot);
        await RunAsync(shell, Commands.OpenRecentProject, project);
        Assert.Equal(project, Workspace.ProjectRoot);
        await RunAsync(shell, Commands.ClearRecentProjects);
        Assert.Empty(Workspace.RecentProjects);
    }

    [Fact]
    public async Task ThePanel_CanBeHiddenAndFocused_AndHasTheRememberedWidth()
    {
        var shell = Render<Shell>();
        Assert.Contains("--explorer-width: 256px", shell.Find(".shell").GetAttribute("style"));
        Layout.SetExplorerWidth(320);
        shell.WaitForAssertion(() => Assert.Contains("--explorer-width: 320px", shell.Find(".shell").GetAttribute("style")));

        await RunAsync(shell, Commands.ToggleExplorer);
        shell.WaitForAssertion(() => Assert.Empty(shell.FindAll(".explorer")));
        Assert.Contains("explorer-hidden", shell.Find(".shell").ClassName);

        await RunAsync(shell, Commands.FocusExplorer);
        shell.WaitForAssertion(() => Assert.NotNull(shell.Find(".explorer-link")));
        Assert.True(Layout.ExplorerVisible);
    }

    [Fact]
    public async Task ProjectSettings_IsOfferedOnlyForANoteInAProject()
    {
        var shell = await RenderWithNoteAsync();
        await shell.Find(".menu-bar-item").ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());
        bool IsEnabled(string label) =>
            shell.FindAll("[role=menuitem]").Single(item => item.TextContent.Contains(label)).GetAttribute("aria-disabled") != "true";

        shell.WaitForAssertion(() => Assert.False(IsEnabled("Project Settings")));
        Assert.False(IsEnabled("Close Project"));
    }

    [Fact]
    public async Task FileCommands_GoToTheActiveNote()
    {
        var path = UserFolder.File("note.md");
        await File.WriteAllTextAsync(path, "# Note");
        var shell = Render<Shell>();
        FileDialogs.OpenAnswers.Enqueue(path);

        await RunAsync(shell, Commands.Save);
        await RunAsync(shell, Commands.OpenFile);
        Assert.Equal(path, Workspace.ActiveNote!.NotePath);
        Assert.Single(Workspace.ActiveGroup.Tabs);

        Type(Workspace.ActiveNote, "# Edited");
        await RunAsync(shell, Commands.Save);
        await RunAsync(shell, Commands.SaveAll);
        Assert.Equal("# Edited", await File.ReadAllTextAsync(path));

        FileDialogs.SaveAnswers.Enqueue(UserFolder.File("copy.md"));
        await RunAsync(shell, Commands.SaveAs);
        Assert.Equal(UserFolder.File("copy.md"), Workspace.ActiveNote.NotePath);

        await RunAsync(shell, Commands.OpenRecentFile, path);
        Assert.Equal(path, Workspace.ActiveNote!.NotePath);

        await RunAsync(shell, Commands.ClearRecentFiles);
        Assert.Empty(Workspace.RecentFiles);

        await RunAsync(shell, Commands.NewNote);
        Assert.Null(Workspace.ActiveNote!.NotePath);
        Assert.Equal(3, Workspace.ActiveGroup.Tabs.Count);

        await RunAsync(shell, Commands.ToggleAutoSave);
        Assert.True(Workspace.ActiveNote.Settings.AutoSave);
    }

    [Fact]
    public async Task Exit_AsksAboutUnsavedChanges_First()
    {
        var shell = await RenderWithNoteAsync();
        Type(Workspace.ActiveNote!, "draft");

        var exit = RunAsync(shell, Commands.Exit);
        shell.WaitForAssertion(() => Assert.Equal("Unsaved Changes", shell.Find("#dialog-title").TextContent));
        Assert.Equal("Untitled", shell.Find(".dialog-items li").TextContent);
        await shell.InvokeAsync(Dialogs.Cancel);
        await exit;
        Assert.False(Lifetime.Exited);

        exit = RunAsync(shell, Commands.Exit);
        shell.WaitForAssertion(() => shell.Find(".dialog"));
        await shell.InvokeAsync(() => Dialogs.Complete("dontSave"));
        await exit;
        Assert.True(Lifetime.Exited);
    }
    [Fact]
    public async Task RecentFiles_AppearInTheFileMenu()
    {
        var path = UserFolder.File("recent.md");
        await File.WriteAllTextAsync(path, "x");
        var shell = Render<Shell>();
        await RunAsync(shell, Commands.OpenRecentFile, path);

        shell.FindAll(".menu-bar-item")[0].Click();
        shell.FindAll(".menu-item").Single(item => item.QuerySelector(".menu-label")!.TextContent == "Open Recent File").Click();

        Assert.Contains(shell.FindAll(".menu-item"), item => item.QuerySelector(".menu-label")!.TextContent == "1 " + path);
    }

    [Fact]
    public async Task WordWrap_IsRemembered()
    {
        editorObject.Setup<EditorSnapshot>("snapshot").SetResult(new EditorSnapshot("", 0, 0, 0, 0, false));
        var shell = await RenderWithNoteAsync();

        await RunAsync(shell, Commands.ToggleWordWrap);

        Assert.Equal("false", Services.GetRequiredService<Core.Settings.UserData>().Settings.Get(Core.Settings.UserData.WordWrapKey));
        Assert.Equal(Commands.ToggleWordWrap, Assert.Single(EditorCommands()).Arguments[0]);
    }

    [Fact]
    public async Task ToggleSpellcheck_EditsTheNotesFrontMatter()
    {
        var shell = await RenderWithNoteAsync();

        await RunAsync(shell, Commands.ToggleSpellcheck);

        Assert.Contains(editorObject.Invocations, invocation => invocation.Identifier == "applyEdit");
        Assert.Empty(EditorCommands());
    }

    [Fact]
    public async Task ProjectSettings_OpenInTheirOwnTab_WhereEditingStops()
    {
        await OpenNoteTabAsync("note.md", "# Note");
        var shell = Render<Shell>();
        shell.WaitForAssertion(() => Assert.Contains(JSInterop.Invocations, invocation => invocation.Identifier == "createEditor"));

        await RunAsync(shell, Commands.ProjectSettings);
        await RunAsync(shell, Commands.ProjectSettings);

        shell.WaitForAssertion(() => Assert.Single(shell.FindAll(".settings-page")));
        Assert.Equal(TabKind.ProjectSettings, Workspace.ActiveTab!.Kind);
        await RunAsync(shell, Commands.Undo);
        await RunAsync(shell, Commands.TogglePreview);
        await RunAsync(shell, Commands.Save);
        Assert.Empty(EditorCommands());
        Assert.Empty(shell.FindAll("article.preview"));

        shell.Find(".settings-close").Click();
        shell.WaitForAssertion(() => Assert.Empty(shell.FindAll(".settings-page")));
    }

    [Fact]
    public async Task TabCommands_RunInTheWorkspace()
    {
        var a = await OpenNoteTabAsync("a.md", "# A");
        var b = await OpenNoteTabAsync("b.md", "# B");
        var shell = Render<Shell>();

        await RunAsync(shell, Commands.PreviousTab);
        Assert.Equal(a, Workspace.ActiveTab);
        await RunAsync(shell, Commands.NextTab);
        await RunAsync(shell, Commands.NextRecentTab);
        Assert.Equal(a, Workspace.ActiveTab);
        await shell.InvokeAsync(shell.Instance.ControlReleased);
        await RunAsync(shell, Commands.PreviousRecentTab);
        await shell.InvokeAsync(shell.Instance.ControlReleased);
        Assert.Equal(b, Workspace.ActiveTab);

        await RunAsync(shell, Commands.PinTab, b.Id);
        Assert.True(b.IsPinned);
        await RunAsync(shell, Commands.UnpinTab, b.Id);
        await RunAsync(shell, Commands.DuplicateTab, a.Id);
        Assert.Equal(3, Workspace.ActiveGroup.Tabs.Count);
        await RunAsync(shell, Commands.CloseTabsToTheRight, a.Id);
        await RunAsync(shell, Commands.CloseTabsToTheLeft, Workspace.ActiveGroup.Tabs[^1].Id);
        await RunAsync(shell, Commands.CloseOtherTabs, a.Id);
        Assert.Equal([a], Workspace.ActiveGroup.Tabs);

        await RunAsync(shell, Commands.CloseTab);
        await RunAsync(shell, Commands.ReopenClosedTab);
        Assert.Equal("A", Workspace.ActiveTab!.Title);
        await RunAsync(shell, Commands.NewTab);
        await RunAsync(shell, Commands.CloseUnpinnedTabs);
        await RunAsync(shell, Commands.CloseAllTabs);
        await RunAsync(shell, Commands.CloseTab, "gone");
        Assert.Equal(TabKind.NewTab, Assert.Single(Workspace.ActiveGroup.Tabs).Kind);
    }

    [Fact]
    public async Task OnlyTheActiveTabsPane_IsShown()
    {
        await OpenNoteTabAsync("a.md", "# A");
        var b = await OpenNoteTabAsync("b.md", "# B");

        var shell = Render<Shell>();

        var panes = shell.FindAll(".document-pane");
        Assert.Equal(2, panes.Count);
        Assert.Contains("hidden", panes[0].ClassList);
        Assert.Equal($"panel-{b.Id}", shell.Find(".document-pane:not(.hidden)").Id);
    }

    [Fact]
    public async Task GroupCommands_SplitAndFocusGroups()
    {
        var a = await OpenNoteTabAsync("a.md", "# A");
        var shell = Render<Shell>();

        await RunAsync(shell, Commands.SplitRight);
        await RunAsync(shell, Commands.SplitDown, a.Id);
        await RunAsync(shell, Commands.SplitLeft, a.Id);
        await RunAsync(shell, Commands.SplitUp, a.Id);
        Assert.Equal(5, Workspace.Groups.Count);

        // Left to right, top to bottom: Left, Up, a's group, Down, Right.
        await RunAsync(shell, Commands.FocusGroup3);
        Assert.Same(a, Workspace.ActiveTab);
        await RunAsync(shell, Commands.FocusGroupLeft);
        Assert.Same(Workspace.Groups[0], Workspace.ActiveGroup);
        await RunAsync(shell, Commands.FocusGroupRight);
        await RunAsync(shell, Commands.FocusGroupBelow);
        Assert.Same(Workspace.Groups[3], Workspace.ActiveGroup);
        await RunAsync(shell, Commands.FocusGroupAbove);
        Assert.Same(a, Workspace.ActiveTab);

        shell.WaitForAssertion(() => Assert.Equal(5, shell.FindAll(".tab-strip").Count));
        Assert.Equal(5, shell.FindAll(".document-pane:not(.hidden)").Count);
        Assert.Single(shell.FindAll(".tab-strip:not(.inactive-group)"));
    }
    [Fact]
    public async Task TheMenuBar_KnowsTheFilesState()
    {
        await File.WriteAllBytesAsync(UserFolder.File("old.txt"), [0xE9]);
        var shell = Render<Shell>();
        var opening = RunAsync(shell, Commands.OpenRecentFile, UserFolder.File("old.txt"));
        shell.WaitForAssertion(() => shell.Find(".dialog"));
        await shell.InvokeAsync(() => Dialogs.Complete("ok"));
        await opening;

        shell.FindAll(".menu-bar-item")[0].Click();

        var save = shell.FindAll(".menu-item").Single(item => item.QuerySelector(".menu-label")!.TextContent == "Save");
        Assert.Equal("true", save.GetAttribute("aria-disabled"));
        Assert.Equal(FileStatus.ReadOnlyReason, save.GetAttribute("title"));
    }

    [Fact]
    public async Task WindowCommands_OpenANewWindow_AndMoveATabToOne_WithItsPlacement()
    {
        editorObject.Setup<MarkdownEditor.EditorPlacement>("placement").SetResult(new MarkdownEditor.EditorPlacement(1, 2, 0));
        var a = await OpenNoteTabAsync("a.md", "# A");
        var shell = Render<Shell>();
        shell.WaitForAssertion(() => Assert.Contains(JSInterop.Invocations, invocation => invocation.Identifier == "createEditor"));

        await RunAsync(shell, Commands.NewWindow);
        await RunAsync(shell, Commands.MoveToNewWindow, a.Id);
        Assert.Single(Opener.Opened);
        Workspace.NewTab();
        await RunAsync(shell, Commands.MoveToNewWindow, a.Id);

        Assert.Equal([null, new MovedTab(TabKind.Note, a.Document, IsPinned: false, new TabPlacement(1, 2, 0, IsPreview: false, 0))], Opener.Opened);
        Assert.DoesNotContain(a, Workspace.AllTabs);
    }

    [Fact]
    public void AHostedShell_ConnectsToItsWindow_AndStartsWithTheTabMovedToIt()
    {
        var host = new FakeWindowHost();
        var note = OpenNotes.CreateUntitled(Dialogs, work => work());
        var movedTab = new MovedTab(TabKind.Note, note, IsPinned: true, Placement: null);

        Render<Shell>(parameters => parameters.Add(shell => shell.Window, new WindowStart(host, new FakeFileDrops(), movedTab)));
        Services.GetRequiredService<WindowConnection>().SetTitle("Connected");

        Assert.Equal("Connected", host.Title);
        Assert.Same(note, Workspace.ActiveNote);
        Assert.True(Workspace.ActiveTab!.IsPinned);
        Assert.Single(Workspace.AllTabs);
    }

    [Fact]
    public void AShellReopenedFromTheSession_StartsWithItsWindowsTabs()
    {
        var restored = new SavedWindow(new SavedGroup([new SavedTab(TabKind.NewTab, IsPinned: true), new SavedTab(TabKind.NewTab)], 1), 0);

        var shell = Render<Shell>(parameters => parameters.Add(shell => shell.Window, new WindowStart(new FakeWindowHost(), new FakeFileDrops(), Restored: restored)));

        shell.WaitForAssertion(() => Assert.Equal(2, Workspace.AllTabs.Count()));
        Assert.True(Workspace.AllTabs.First().IsPinned);
        Assert.Equal(Workspace.AllTabs.Last(), Workspace.ActiveTab);
    }

    [Fact]
    public async Task ForTheSession_ATabsPlaceIsReadFromItsPane_UnknownOnceItsClosed()
    {
        editorObject.Setup<MarkdownEditor.EditorPlacement>("placement").SetResult(new MarkdownEditor.EditorPlacement(4, 6, 1));
        var shell = await RenderWithNoteAsync();
        var note = Workspace.ActiveTab!;

        Assert.Equal(new TabPlacement(4, 6, 1, IsPreview: false, 0), await Workspace.ReadPlacement!(note));

        await shell.InvokeAsync(() => Workspace.CloseAsync(note));
        shell.Render();
        Assert.Null(await Workspace.ReadPlacement(note));
    }

    [Fact]
    public async Task ATabWhosePlaceCantBeRead_IsUnknown()
    {
        editorObject.Setup<MarkdownEditor.EditorPlacement>("placement").SetException(new Microsoft.JSInterop.JSException("gone"));
        await RenderWithNoteAsync();

        Assert.Null(await Workspace.ReadPlacement!(Workspace.ActiveTab!));
    }
}
