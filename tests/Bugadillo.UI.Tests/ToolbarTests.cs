using Bugadillo.Core.Keyboard;
using Microsoft.AspNetCore.Components.Web;

namespace Bugadillo.UI.Tests;

public sealed class ToolbarTests : UiTestContext
{
    private readonly List<CommandRequest> requests = [];

    private IRenderedComponent<ToolbarButtons> RenderToolbar(bool isPreview = false) =>
        Render<ToolbarButtons>(parameters => parameters
            .Add(toolbar => toolbar.IsPreview, isPreview)
            .Add(toolbar => toolbar.OnCommand, request => requests.Add(request)));

    private static AngleSharp.Dom.IElement Button(IRenderedComponent<ToolbarButtons> toolbar, string tooltip) =>
        toolbar.Find($"button[aria-label='{tooltip}']");

    [Fact]
    public void ForAPlainTextFile_TheMarkdownButtonsAreOff()
    {
        var toolbar = Render<ToolbarButtons>(parameters => parameters.Add(shown => shown.IsPlainText, true));

        Assert.True(Button(toolbar, "Insert Footnote").HasAttribute("disabled"));
    }

    [Fact]
    public void ShowsTheButtonsWithIcons()
    {
        var toolbar = RenderToolbar();

        Assert.Equal(["View", "Toggle Preview", "Insert Table", "Insert Footnote", "Bookmark"], toolbar.FindAll(".toolbar-button").Select(button => button.GetAttribute("aria-label")));
        Assert.Contains("icons/footnote.svg", Button(toolbar, "Insert Footnote").QuerySelector(".icon")!.GetAttribute("style"));
    }

    [Fact]
    public void Placeholders_AreDisabledAndSaySo()
    {
        var toolbar = RenderToolbar();

        Assert.True(Button(toolbar, "View").HasAttribute("disabled"));
        Assert.Equal("Bookmark (not available yet)", Button(toolbar, "Bookmark").GetAttribute("title"));
        Assert.Equal("Insert Footnote", Button(toolbar, "Insert Footnote").GetAttribute("title"));
    }

    [Fact]
    public void TogglePreview_ShowsWhetherThePreviewIsOn()
    {
        Assert.Equal("false", Button(RenderToolbar(), "Toggle Preview").GetAttribute("aria-pressed"));
        Assert.Equal("true", Button(RenderToolbar(isPreview: true), "Toggle Preview").GetAttribute("aria-pressed"));
    }

    [Fact]
    public void InsertButtons_AreDisabledInThePreview()
    {
        var toolbar = RenderToolbar(isPreview: true);

        Assert.True(Button(toolbar, "Insert Footnote").HasAttribute("disabled"));
        Assert.True(Button(toolbar, "Insert Table").HasAttribute("disabled"));
        Assert.False(Button(toolbar, "Toggle Preview").HasAttribute("disabled"));
    }

    [Fact]
    public void Buttons_RunTheirCommands()
    {
        var toolbar = RenderToolbar();

        Button(toolbar, "Insert Footnote").Click();
        Button(toolbar, "Toggle Preview").Click();

        Assert.Equal([new CommandRequest(Commands.InsertFootnote), new CommandRequest(Commands.TogglePreview)], requests);
    }

    [Fact]
    public void InsertTable_OpensThePicker_AndInsertsThePickedSize()
    {
        var toolbar = RenderToolbar();

        Button(toolbar, "Insert Table").Click();
        Assert.Equal("true", Button(toolbar, "Insert Table").GetAttribute("aria-expanded"));
        toolbar.FindAll(".table-picker-cell")[Settings.TablePickerSize + 2].Click();

        Assert.Equal([new CommandRequest(Commands.InsertTable, new TableSize(2, 3))], requests);
        Assert.Empty(toolbar.FindAll(".table-picker"));
    }

    [Fact]
    public void InsertTable_Canceled_ClosesThePickerAndRefocusesTheButton()
    {
        var toolbar = RenderToolbar();
        Button(toolbar, "Insert Table").Click();

        toolbar.Find(".table-picker").KeyDown(new KeyboardEventArgs { Key = "Escape" });

        Assert.Empty(toolbar.FindAll(".table-picker"));
        Assert.Empty(requests);
        Assert.Contains(JSInterop.Invocations, invocation => invocation.Identifier == "Blazor._internal.domWrapper.focus");
    }

    [Fact]
    public void InsertTable_ClickedAgain_ClosesThePicker()
    {
        var toolbar = RenderToolbar();

        Button(toolbar, "Insert Table").Click();
        Button(toolbar, "Insert Table").Click();

        Assert.Empty(toolbar.FindAll(".table-picker"));
    }
}
