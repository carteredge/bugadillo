using AngleSharp.Dom;
using Bugadillo.Core.Keyboard;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace Bugadillo.UI.Tests;

public sealed class ExplorerPanelTests : UiTestContext
{
    private readonly BunitJSModuleInterop module;
    private readonly List<CommandRequest> commands = [];
    private string project = null!;

    public ExplorerPanelTests()
    {
        module = JSInterop.SetupModule("./_content/Bugadillo.UI/explorer.js");
        module.Mode = JSRuntimeMode.Loose;
    }

    private async Task<IRenderedComponent<ExplorerPanel>> RenderAsync(bool openProject = true)
    {
        await StartWorkspaceAsync();
        project = UserFolder.File("Project");
        foreach (var path in new[] { @"Chapters\one.md", @"Chapters\two.md", "intro.md", "map.png", "index.yaml" })
        {
            var full = Path.Combine(project, path);
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            await File.WriteAllTextAsync(full, "# " + Path.GetFileNameWithoutExtension(path));
        }

        if (openProject)
        {
            await Workspace.OpenProjectAsync(project);
        }

        return Render<ExplorerPanel>(parameters => parameters.Add(panel => panel.OnCommand, (CommandRequest request) => commands.Add(request)));
    }

    private static string[] Rows(IRenderedComponent<ExplorerPanel> panel) =>
        panel.FindAll("[role=treeitem]").Select(row => row.GetAttribute("aria-level") + ":" + row.QuerySelector(".explorer-name")!.TextContent).ToArray();

    private static Task KeyAsync(IRenderedComponent<ExplorerPanel> panel, string key, bool control = false) =>
        panel.Find(".explorer-tree").KeyDownAsync(new KeyboardEventArgs { Key = key, CtrlKey = control });

    [Fact]
    public async Task WithNoFolderOpen_OnlyOpenFolderIsShown_AndOpensTheChosenFolder()
    {
        var panel = await RenderAsync(openProject: false);
        Assert.Empty(panel.FindAll(".explorer-tree"));
        FileDialogs.FolderAnswers.Enqueue(project);

        await panel.Find(".explorer-link").ClickAsync(new MouseEventArgs());

        panel.WaitForAssertion(() => Assert.Equal(["1:Chapters", "1:intro.md", "1:map.png"], Rows(panel)));
        Assert.Equal("Project", panel.Find(".explorer-title").TextContent);
        Assert.Equal(Workspace.ProjectRoot, panel.Find(".explorer-title").GetAttribute("title"));
    }

    [Fact]
    public async Task TheChevron_ExpandsAFolder_WhileClickingTheFolder_OnlySelectsIt()
    {
        var panel = await RenderAsync();

        await panel.Find(".explorer-row").ClickAsync(new MouseEventArgs());
        Assert.Equal(3, Rows(panel).Length);
        Assert.Equal("true", panel.Find(".explorer-row").GetAttribute("aria-selected"));
        Assert.Equal("false", panel.Find(".explorer-row").GetAttribute("aria-expanded"));

        await panel.Find(".explorer-chevron").ClickAsync(new MouseEventArgs());
        Assert.Equal(["1:Chapters", "2:one.md", "2:two.md", "1:intro.md", "1:map.png"], Rows(panel));
        Assert.Equal("Collapse", panel.Find("button.explorer-chevron").GetAttribute("aria-label"));
        Assert.Equal("explorer-row-0", panel.Find(".explorer-tree").GetAttribute("aria-activedescendant"));
    }

    [Fact]
    public async Task ClickingAFile_SoftOpensIt_AndDoubleClickingKeepsIt()
    {
        var panel = await RenderAsync();

        await panel.FindAll(".explorer-row")[1].ClickAsync(new MouseEventArgs());

        Assert.Equal("intro", Workspace.ActiveNote!.Title);
        Assert.True(Workspace.ActiveTab!.IsSoft);
        Assert.Contains("selected", panel.FindAll(".explorer-row")[1].ClassName);

        await panel.FindAll(".explorer-row")[1].DoubleClickAsync(new MouseEventArgs());
        await panel.FindAll(".explorer-row")[0].DoubleClickAsync(new MouseEventArgs());
        Assert.False(Workspace.ActiveTab!.IsSoft);
        Assert.Single(Workspace.AllTabs);
    }

    [Fact]
    public async Task TheKeys_MoveThroughTheTree_AndEnterOpensTheSelection()
    {
        var panel = await RenderAsync();

        await KeyAsync(panel, "ArrowDown");
        await KeyAsync(panel, "ArrowRight");
        Assert.Equal(5, Rows(panel).Length);
        await KeyAsync(panel, "ArrowRight");
        await KeyAsync(panel, "ArrowLeft");
        await KeyAsync(panel, "ArrowLeft");
        Assert.Equal(3, Rows(panel).Length);
        await KeyAsync(panel, "ArrowRight", control: true);
        Assert.Equal(5, Rows(panel).Length);
        await KeyAsync(panel, "ArrowLeft", control: true);
        await KeyAsync(panel, "End");
        await KeyAsync(panel, "ArrowUp");
        await KeyAsync(panel, "Home");
        await KeyAsync(panel, "ArrowDown");
        await KeyAsync(panel, "Tab");
        await KeyAsync(panel, "Enter");

        Assert.Equal("intro", Workspace.ActiveNote!.Title);
        panel.WaitForAssertion(() => Assert.Contains(module.Invocations, invocation => invocation.Identifier == "revealRow"));
    }

    [Fact]
    public async Task Search_FiltersTheTree_AndEscClearsIt()
    {
        var panel = await RenderAsync();

        await KeyAsync(panel, "f", control: true);
        var search = panel.Find(".explorer-search");
        await search.InputAsync(new ChangeEventArgs { Value = "two" });
        Assert.Equal(["1:Chapters", "2:two.md"], Rows(panel));
        Assert.Equal("true", panel.Find(".explorer-button[aria-label=Search]").GetAttribute("aria-pressed"));

        await search.KeyDownAsync(new KeyboardEventArgs { Key = "Enter" });
        Assert.Equal("true", panel.Find(".explorer-row").GetAttribute("aria-selected"));
        await panel.Find(".explorer-search").KeyDownAsync(new KeyboardEventArgs { Key = "a" });
        await panel.Find(".explorer-search").KeyDownAsync(new KeyboardEventArgs { Key = "Escape" });

        Assert.Empty(panel.FindAll(".explorer-search"));
        Assert.Equal(3, Rows(panel).Length);
    }

    [Fact]
    public async Task TheSearchButton_OpensAndClosesTheSearch()
    {
        var panel = await RenderAsync();

        await panel.Find(".explorer-button[aria-label=Search]").ClickAsync(new MouseEventArgs());
        await panel.Find(".explorer-search").InputAsync(new ChangeEventArgs { Value = "one" });
        await panel.Find(".explorer-button[aria-label=Search]").ClickAsync(new MouseEventArgs());

        Assert.Empty(panel.FindAll(".explorer-search"));
        Assert.Equal("", Workspace.Explorer.Filter);
    }

    [Fact]
    public async Task TheMoreMenu_ShowsAllFiles_WithItsCheckMark()
    {
        var panel = await RenderAsync();
        Layout.ToggleShowAllFiles();

        await panel.Find(".explorer-button[aria-label=More]").ClickAsync(new MouseEventArgs { ClientX = 10, ClientY = 20 });

        var item = panel.Find(".context-menu [role=menuitemcheckbox]");
        Assert.Contains("Show All Files", item.TextContent);
        Assert.Equal("true", item.GetAttribute("aria-checked"));
        Assert.Contains("1:index.yaml", Rows(panel));
        await item.ClickAsync(new MouseEventArgs());
        Assert.Equal(Commands.ToggleShowAllFiles, Assert.Single(commands).Command);
    }

    [Fact]
    public async Task EachRowsIcon_ShowsWhatKindOfItemItIs()
    {
        var panel = await RenderAsync();
        Directory.CreateDirectory(Path.Combine(project, ".bdproj"));
        await File.WriteAllTextAsync(Path.Combine(project, ".bdproj", "dictionary.txt"), "");
        await File.WriteAllTextAsync(Path.Combine(project, "report.pdf"), "");
        FolderWatcher.Change(project);
        Layout.ToggleShowAllFiles();

        await panel.InvokeAsync(Workspace.Explorer.ExpandAll);

        panel.WaitForAssertion(() => Assert.Equal(
            [
                ".bdproj:folder", "dictionary.txt:settings", "Chapters:folder-filled", "one.md:document", "two.md:document",
                "index.yaml:settings", "intro.md:document", "map.png:image", "report.pdf:file",
            ],
            panel.FindAll(".explorer-row").Select(row => row.QuerySelector(".explorer-name")!.TextContent + ":" + IconOf(row))));
    }

    private static string IconOf(AngleSharp.Dom.IElement row) =>
        System.Text.RegularExpressions.Regex.Match(row.QuerySelector(".explorer-icon")!.GetAttribute("style")!, @"icons/([\w-]+)\.svg").Groups[1].Value;

    [Fact]
    public async Task ChangesOnDisk_AppearInTheTree()
    {
        var panel = await RenderAsync();
        await File.WriteAllTextAsync(Path.Combine(project, "added.md"), "");

        FolderWatcher.Change(project);

        panel.WaitForAssertion(() => Assert.Contains("1:added.md", Rows(panel)));
    }

    [Fact]
    public async Task ThePanelsEdge_IsSetUpWithTheEnvironmentsLimits_AndSetsTheWidth()
    {
        var panel = await RenderAsync();

        var registration = Assert.Single(module.Invocations, invocation => invocation.Identifier == "registerExplorerPanel");
        var options = registration.Arguments[3]!;
        Assert.Equal(Settings.MinimumExplorerWidthPixels, options.GetType().GetProperty("minimumWidth")!.GetValue(options));
        await panel.InvokeAsync(() => panel.Instance.SetWidth(300));
        Assert.Equal(300, Layout.ExplorerWidth);
    }

    [Fact]
    public async Task Focusing_SelectsTheFirstItem_OrFocusesOpenFolder()
    {
        var panel = await RenderAsync();
        await panel.InvokeAsync(panel.Instance.FocusAsync);
        Assert.Equal(Path.Combine(Workspace.ProjectRoot!, "Chapters"), Workspace.Explorer.Selected);
        panel.WaitForAssertion(() => Assert.Contains(JSInterop.Invocations, invocation => invocation.Identifier == "Blazor._internal.domWrapper.focus"));

        await Workspace.CloseProjectAsync();
        await panel.InvokeAsync(panel.Instance.FocusAsync);
        Assert.NotNull(panel.Find(".explorer-link"));
    }

    private static IElement NameBox(IRenderedComponent<ExplorerPanel> panel) => panel.Find(".explorer-name-box");

    private static Task TypeNameAsync(IRenderedComponent<ExplorerPanel> panel, string name) => NameBox(panel).InputAsync(new ChangeEventArgs { Value = name });

    private static Task NameKeyAsync(IRenderedComponent<ExplorerPanel> panel, string key) => NameBox(panel).KeyDownAsync(new KeyboardEventArgs { Key = key });

    // Runs an action that asks a question, answers it once it shows, and waits for the action to finish.
    private async Task AnsweringAsync(IRenderedComponent<ExplorerPanel> panel, Func<Task> action, string title, string choice)
    {
        var running = panel.InvokeAsync(action);
        panel.WaitForAssertion(() => Assert.Equal(title, Dialogs.Current?.Title));
        await panel.InvokeAsync(() => Dialogs.Complete(choice));
        await running;
    }

    private static IElement MenuItem(IRenderedComponent<ExplorerPanel> panel, string label) =>
        panel.FindAll(".menu-item").Single(item => item.QuerySelector(".menu-label")!.TextContent == label);

    [Fact]
    public async Task NewFile_NamesItInABox_InTheSelectedFolder_ThenOpensTheNoteInANormalTab()
    {
        var panel = await RenderAsync();
        await panel.FindAll(".explorer-row")[0].ClickAsync(new MouseEventArgs());

        await panel.Find(".explorer-button[aria-label='New File']").ClickAsync(new MouseEventArgs());
        Assert.Equal(["1:Chapters", "2:one.md", "2:two.md", "1:intro.md", "1:map.png"], Rows(panel));
        Assert.Equal("1", panel.Find(".explorer-row.naming").GetAttribute("style")![^1..]);
        Assert.Contains(module.Invocations, invocation => invocation.Identifier == "focusNameBox");

        await TypeNameAsync(panel, "one");
        Assert.Contains("invalid", NameBox(panel).ClassList);
        await NameKeyAsync(panel, "Enter");
        Assert.NotEmpty(panel.FindAll(".explorer-name-box"));

        await TypeNameAsync(panel, "three");
        Assert.DoesNotContain("invalid", NameBox(panel).ClassList);
        await NameKeyAsync(panel, "Enter");

        Assert.True(File.Exists(Path.Combine(project, "Chapters", "three.md")));
        Assert.Equal("three", Workspace.ActiveNote!.Title);
        Assert.False(Workspace.ActiveTab!.IsSoft);
        Assert.Empty(panel.FindAll(".explorer-name-box"));
    }

    [Fact]
    public async Task NewFolder_ByTheMenusOnEmptySpace_GoesAtTheTop_AndEscOrAnUnusableNameAwayCancels()
    {
        var panel = await RenderAsync();
        await panel.FindAll(".explorer-row")[1].ClickAsync(new MouseEventArgs());

        await panel.Find(".explorer-tree").ContextMenuAsync(new MouseEventArgs { ClientX = 5, ClientY = 5 });
        await MenuItem(panel, "New Folder...").ClickAsync(new MouseEventArgs());
        Assert.Equal("0", panel.Find(".explorer-row.naming").GetAttribute("style")![^1..]);
        await NameKeyAsync(panel, "Escape");
        Assert.Empty(panel.FindAll(".explorer-name-box"));

        await panel.Find(".explorer-button[aria-label='New Folder']").ClickAsync(new MouseEventArgs());
        await TypeNameAsync(panel, "bad:name");
        await NameBox(panel).BlurAsync(new FocusEventArgs());
        Assert.Empty(panel.FindAll(".explorer-name-box"));

        await panel.Find(".explorer-button[aria-label='New Folder']").ClickAsync(new MouseEventArgs());
        await TypeNameAsync(panel, "Drafts");
        await NameBox(panel).BlurAsync(new FocusEventArgs());
        Assert.True(Directory.Exists(Path.Combine(project, "Drafts")));
        Assert.Equal([Path.Combine(project, "Drafts")], Workspace.Explorer.SelectedPaths);
    }

    [Fact]
    public async Task F2_RenamesInPlace_StartingWithTheNameBeforeItsExtensionSelected()
    {
        var panel = await RenderAsync();
        await panel.FindAll(".explorer-row")[1].ClickAsync(new MouseEventArgs());

        await KeyAsync(panel, "F2");

        Assert.Equal("intro.md", NameBox(panel).GetAttribute("value"));
        var focus = Assert.Single(module.Invocations, invocation => invocation.Identifier == "focusNameBox");
        Assert.Equal(5, focus.Arguments[1]);
        await TypeNameAsync(panel, "Intro.md");
        await AnsweringAsync(panel, () => NameKeyAsync(panel, "Enter"), "Update Links to \"Intro.md\"?", "dontUpdate");
        Assert.Contains("1:Intro.md", Rows(panel));
        Assert.Equal(Path.Combine(project, "Intro.md"), Workspace.ActiveNote!.NotePath);
    }

    [Fact]
    public async Task CtrlAndShiftClicks_Select_WithoutOpening_AndTheMenuActsOnTheSelection()
    {
        var panel = await RenderAsync();
        await panel.FindAll(".explorer-row")[1].ClickAsync(new MouseEventArgs { CtrlKey = true });
        await panel.FindAll(".explorer-row")[2].ClickAsync(new MouseEventArgs { ShiftKey = true });
        Assert.Null(Workspace.ActiveNote);
        Assert.Equal(2, panel.FindAll(".explorer-row.selected").Count);
        Assert.Equal("true", panel.Find(".explorer-tree").GetAttribute("aria-multiselectable"));

        await panel.FindAll(".explorer-row")[2].ContextMenuAsync(new MouseEventArgs { ClientX = 5, ClientY = 5 });
        await MenuItem(panel, "Copy").ClickAsync(new MouseEventArgs());
        Assert.Equal([Path.Combine(project, "intro.md"), Path.Combine(project, "map.png")], FileClipboard.Content!.Paths);

        await panel.FindAll(".explorer-row")[0].ContextMenuAsync(new MouseEventArgs { ClientX = 5, ClientY = 5 });
        Assert.Equal(["1:Chapters"], panel.FindAll(".explorer-row.selected").Select(row => "1:" + row.QuerySelector(".explorer-name")!.TextContent));
        await MenuItem(panel, "Paste").ClickAsync(new MouseEventArgs());
        Assert.True(File.Exists(Path.Combine(project, "Chapters", "map.png")));
    }

    [Fact]
    public async Task TheTreesKeys_SelectExtendDeleteUndoAndRedo()
    {
        var panel = await RenderAsync();
        await panel.FindAll(".explorer-row")[1].ClickAsync(new MouseEventArgs { CtrlKey = true });
        await KeyAsync(panel, "ArrowDown");
        await panel.Find(".explorer-tree").KeyDownAsync(new KeyboardEventArgs { Key = "ArrowUp", ShiftKey = true });
        Assert.Equal(2, Workspace.Explorer.SelectedPaths.Count);
        await KeyAsync(panel, "a", control: true);
        Assert.Equal(3, Workspace.Explorer.SelectedPaths.Count);

        var deleting = panel.Find(".explorer-tree").KeyDownAsync(new KeyboardEventArgs { Key = "Delete" });
        panel.WaitForAssertion(() => Assert.Equal("Move 3 Items to the Recycle Bin?", Dialogs.Current?.Title));
        await panel.InvokeAsync(() => Dialogs.Complete("recycle"));
        await deleting;
        panel.WaitForAssertion(() => Assert.Empty(Rows(panel)));

        await KeyAsync(panel, "z", control: true);
        panel.WaitForAssertion(() => Assert.Equal(3, Rows(panel).Length));
        await KeyAsync(panel, "y", control: true);
        panel.WaitForAssertion(() => Assert.Empty(Rows(panel)));
    }

    [Fact]
    public async Task EscAndEmptySpace_Deselect_AndSpaceAndCtrlSpace_SelectAtTheCursor()
    {
        var panel = await RenderAsync();
        var chapters = Path.Combine(project, "Chapters");
        var intro = Path.Combine(project, "intro.md");
        await panel.FindAll(".explorer-row")[0].ClickAsync(new MouseEventArgs());

        await KeyAsync(panel, "Escape");
        Assert.Empty(Workspace.Explorer.SelectedPaths);
        Assert.Equal(chapters, Workspace.Explorer.Selected);
        Assert.Contains("focused", panel.FindAll(".explorer-row")[0].ClassList);

        await KeyAsync(panel, "ArrowDown", control: true);
        await KeyAsync(panel, " ", control: true);
        await KeyAsync(panel, "ArrowDown", control: true);
        await KeyAsync(panel, " ", control: true);
        Assert.Equal([intro, Path.Combine(project, "map.png")], Workspace.Explorer.SelectedPaths);
        await KeyAsync(panel, " ", control: true);
        Assert.Equal([intro], Workspace.Explorer.SelectedPaths);
        Assert.Null(Workspace.ActiveNote);

        await KeyAsync(panel, "ArrowUp", control: true);
        await KeyAsync(panel, " ");
        Assert.Equal([intro], Workspace.Explorer.SelectedPaths);
        Assert.Equal("intro", Workspace.ActiveNote!.Title);
        Assert.True(Workspace.ActiveTab!.IsSoft);

        await panel.Find(".explorer-tree").ClickAsync(new MouseEventArgs());
        Assert.Null(Workspace.Explorer.Selected);
        Assert.Empty(Workspace.Explorer.SelectedPaths);
        FileClipboard.Content = new Core.Hosting.ClipboardFiles([UserFolder.File("outside.md")], false);
        await File.WriteAllTextAsync(UserFolder.File("outside.md"), "");
        await KeyAsync(panel, "v", control: true);
        Assert.True(File.Exists(Path.Combine(project, "outside.md")));
    }

    [Fact]
    public async Task TheProjectFile_OnlyHasEditAsPlainText_AndItOpensTheFileAsText()
    {
        Layout.ToggleShowAllFiles();
        var panel = await RenderAsync();
        await File.WriteAllTextAsync(Path.Combine(project, "project.bdproj"), "title: P\n");
        FolderWatcher.Change(project);
        panel.WaitForElement("[data-path$='project.bdproj']");

        await panel.FindAll("[role=treeitem]")[1].ContextMenuAsync(new MouseEventArgs { ClientX = 5, ClientY = 5 });
        Assert.DoesNotContain(panel.FindAll(".menu-label"), label => label.TextContent == "Edit As Plain Text");
        await panel.Find("[data-path$='project.bdproj']").ContextMenuAsync(new MouseEventArgs { ClientX = 5, ClientY = 5 });
        await MenuItem(panel, "Edit As Plain Text").ClickAsync(new MouseEventArgs());

        Assert.Equal(("project.bdproj", true), (Workspace.ActiveNote!.Title, Workspace.ActiveNote.IsPlainText));
    }

    [Fact]
    public async Task ItemsDraggedInTheTree_MoveOrCopy_OnlyWithinTheProject()
    {
        var panel = await RenderAsync();
        var intro = Path.Combine(project, "intro.md");
        var chapters = Path.Combine(project, "Chapters");

        await panel.InvokeAsync(() => panel.Instance.DropItemsAsync([intro], UserFolder.Path, copy: false));
        await panel.InvokeAsync(() => panel.Instance.DropItemsAsync([intro], chapters, copy: true));
        await AnsweringAsync(panel, () => panel.Instance.DropItemsAsync([Path.Combine(project, "map.png")], chapters, copy: false), "Update Links to \"map.png\"?", "update");

        Assert.True(File.Exists(intro));
        Assert.True(File.Exists(Path.Combine(chapters, "intro.md")));
        Assert.True(File.Exists(Path.Combine(chapters, "map.png")));
        Assert.False(File.Exists(Path.Combine(project, "map.png")));
    }

    [Fact]
    public async Task FilesDroppedFromWindowsExplorer_AreCopiedIn_OnlyWithinTheProject()
    {
        var panel = await RenderAsync();
        var outside = UserFolder.File("outside.md");
        await File.WriteAllTextAsync(outside, "outside");

        Drops.DropOnExplorer(UserFolder.Path, outside);
        Drops.DropOnExplorer(project, outside);

        panel.WaitForAssertion(() => Assert.Contains("1:outside.md", Rows(panel)));
        Assert.True(File.Exists(outside));
    }

    [Fact]
    public async Task OnceDisposed_ItStopsListening()
    {
        var panel = await RenderAsync();

        await DisposeComponentsAsync();
        await File.WriteAllTextAsync(Path.Combine(project, "added.md"), "");
        FolderWatcher.Change(project);

        Assert.Contains(module.Invocations, invocation => invocation.Identifier == "dispose");
    }
}
