using Bugadillo.Core.Display;
using Bugadillo.Core.Keyboard;
using Bugadillo.Core.Menus;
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
        var shell = Render<Shell>();

        await shell.InvokeAsync(() => shell.Instance.RunCommandAsync(new CommandRequest(Commands.InsertTable, new TableSize(2, 3))));

        var invocation = Assert.Single(EditorCommands());
        Assert.Equal(Commands.InsertTable, invocation.Arguments[0]);
        Assert.Equal(new TableSize(2, 3), invocation.Arguments[1]);
    }

    [Fact]
    public async Task TogglePreview_ShowsThePreviewAndStopsEditorCommands()
    {
        var shell = Render<Shell>();

        await shell.InvokeAsync(() => shell.Instance.RunCommand(Commands.TogglePreview));

        shell.WaitForAssertion(() => Assert.Contains("<h1", shell.Find("article.preview").InnerHtml));
        Assert.Equal("true", shell.Find("button[aria-label='Toggle Preview']").GetAttribute("aria-pressed"));
        await shell.InvokeAsync(() => shell.Instance.RunCommand(Commands.Undo));
        Assert.Empty(EditorCommands());
    }

    [Fact]
    public async Task TogglePreviewAgain_ReturnsToTheEditor()
    {
        var shell = Render<Shell>();
        await shell.InvokeAsync(() => shell.Instance.RunCommand(Commands.TogglePreview));

        await shell.InvokeAsync(() => shell.Instance.RunCommand(Commands.TogglePreview));

        shell.WaitForAssertion(() => Assert.Empty(shell.FindAll("article.preview")));
        Assert.Contains(editorObject.Invocations, invocation => invocation.Identifier == "remeasure");
        Assert.Contains(editorObject.Invocations, invocation => invocation.Identifier == "focus");
    }

    [Fact]
    public void Menus_AskTheEditorForItsState()
    {
        var shell = Render<Shell>();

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
    public void ToolbarCommands_RunThroughTheShell()
    {
        var shell = Render<Shell>();

        shell.Find("button[aria-label='Insert Footnote']").Click();

        Assert.Equal(Commands.InsertFootnote, Assert.Single(EditorCommands()).Arguments[0]);
    }

    [Fact]
    public async Task ZoomChanges_RemeasureTheEditor()
    {
        var shell = Render<Shell>();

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
}
