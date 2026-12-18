using Bugadillo.Core.Documents;
using Bugadillo.Core.Markdown;
using Bugadillo.Core.Menus;
using Bugadillo.Core.Settings;
using Bugadillo.Core.Tabs;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace Bugadillo.UI.Tests;

public sealed class DocumentPaneTests : UiTestContext
{
    private const string NoteText = "# Title\n\n![a](a.png)\n\n## Part Two\n";

    private readonly BunitJSModuleInterop editorObject;
    private readonly BunitJSModuleInterop previewModule;
    private readonly JSRuntimeInvocationHandler<string> getText;

    public DocumentPaneTests()
    {
        var module = JSInterop.SetupModule("./_content/Bugadillo.UI/editor.js");
        module.Mode = JSRuntimeMode.Loose;
        editorObject = module.SetupModule(invocation => invocation.Identifier == "createEditor");
        editorObject.Mode = JSRuntimeMode.Loose;
        getText = editorObject.Setup<string>("getText");
        getText.SetResult(NoteText);
        editorObject.Setup<bool>("applyEdit", _ => true).SetResult(true);
        previewModule = JSInterop.SetupModule("./_content/Bugadillo.UI/preview.js");
        previewModule.Mode = JSRuntimeMode.Loose;
    }

    private Tab tab = null!;

    private NoteDocument Note => tab.Document!;

    private async Task<IRenderedComponent<DocumentPane>> RenderWithNoteAsync()
    {
        tab = await OpenNoteTabAsync("note.md", NoteText);
        return RenderPane(tab);
    }

    private IRenderedComponent<DocumentPane> RenderPane(Tab shown, bool isActive = true) =>
        Render<DocumentPane>(parameters => parameters.Add(pane => pane.Tab, shown).Add(pane => pane.IsVisible, isActive).Add(pane => pane.IsActive, isActive));

    private ProjectSettingsEditor SettingsEditor() => new(Note, Dialogs, OpenNotes, NullLogger.Instance);

    [Fact]
    public async Task PreviewLinks_AreHandledByThePane()
    {
        await RenderWithNoteAsync();

        Assert.Contains(previewModule.Invocations, invocation => invocation.Identifier == "registerPreviewLinks");
    }

    [Fact]
    public async Task TheRecoveryTab_ShowsItsPage_WithNothingToEdit()
    {
        var folder = Services.GetRequiredService<UserData>().RecoveryFolder;
        await new Core.Files.RecoveryStore(folder).WriteAsync(Core.Files.RecoveryKey.For(null), "lost work", Clock.Now);
        await StartWorkspaceAsync();

        var pane = RenderPane(Workspace.ActiveTab!);

        Assert.NotNull(pane.Find(".start-page[aria-label=Recovery]"));
        Assert.True((await pane.InvokeAsync(pane.Instance.GetEditorStateAsync)).IsOtherPage);
    }

    [Fact]
    public async Task OtherPages_ShowTheNewTabPageOrProjectSettings_WithNothingToEdit()
    {
        await StartWorkspaceAsync();
        var newTab = RenderPane(Workspace.ActiveTab!);
        Assert.NotNull(newTab.Find(".start-page"));
        Assert.True((await newTab.InvokeAsync(newTab.Instance.GetEditorStateAsync)).IsOtherPage);

        tab = await OpenNoteTabAsync("note.md", NoteText);
        await Workspace.ShowProjectSettingsAsync(tab);
        var settings = RenderPane(Workspace.ActiveTab!);
        Assert.NotNull(settings.Find(".settings-page"));

        await settings.InvokeAsync(settings.Instance.ToggleSpellcheckAsync);
        await settings.InvokeAsync(settings.Instance.TogglePreviewAsync);
        await settings.InvokeAsync(() => settings.Instance.RunEditorCommandAsync("undo"));
        Assert.Empty(AppliedEdits());

        settings.Find(".settings-close").Click();
        Assert.DoesNotContain(Workspace.ActiveGroup.Tabs, open => open.Kind == TabKind.ProjectSettings);
    }

    [Fact]
    public async Task AHeadingLinkToAnotherNote_IsShownByThatNotesTab_OnceItsEditorIsReady()
    {
        var pane = await RenderWithNoteAsync();
        await File.WriteAllTextAsync(UserFolder.File("other.md"), "# Other\n\n## Far\n");

        await pane.InvokeAsync(() => pane.Instance.FollowLink("other.md#far"));
        var other = Workspace.ActiveTab!;
        Assert.Equal("far", other.HeadingToShow);

        getText.SetResult("# Other\n\n## Far\n");
        var otherPane = RenderPane(other);
        otherPane.WaitForAssertion(() => Assert.Contains(editorObject.Invocations, invocation => invocation.Identifier == "reveal"));
        Assert.Null(other.HeadingToShow);
    }

    [Fact]
    public async Task ThePreview_ShowsLocalImagesFromTheNotesFolder()
    {
        var pane = await RenderWithNoteAsync();

        await pane.InvokeAsync(pane.Instance.TogglePreviewAsync);

        var image = pane.Find("article.preview img");
        Assert.StartsWith("https://local-image.bugadillo/?path=", image.GetAttribute("src"));
        Assert.EndsWith("a.png", Uri.UnescapeDataString(image.GetAttribute("src")!));
    }

    [Fact]
    public async Task LinksFromThePreview_AreFollowed()
    {
        var pane = await RenderWithNoteAsync();

        await pane.InvokeAsync(() => pane.Instance.FollowLink("https://example.com"));

        Assert.Equal(["https://example.com/"], Shell.Opened);
    }

    [Fact]
    public async Task AHeadingLinkInTheEditor_RevealsTheHeading()
    {
        var pane = await RenderWithNoteAsync();
        var editor = pane.FindComponent<MarkdownEditor>().Instance;

        await pane.InvokeAsync(() => editor.FollowLink("#part-two"));

        var reveal = Assert.Single(editorObject.Invocations, invocation => invocation.Identifier == "reveal");
        Assert.Equal(NoteText.IndexOf("## Part", StringComparison.Ordinal), reveal.Arguments[0]);
    }

    [Fact]
    public async Task AHeadingLinkInThePreview_ScrollsThePreviewToIt()
    {
        var pane = await RenderWithNoteAsync();
        await pane.InvokeAsync(pane.Instance.TogglePreviewAsync);

        await pane.InvokeAsync(() => pane.Instance.FollowLink("#part-two"));

        pane.WaitForAssertion(() =>
        {
            var scroll = Assert.Single(previewModule.Invocations, invocation => invocation.Identifier == "scrollToAnchor");
            Assert.Equal("part-two", scroll.Arguments[1]);
        });
    }

    [Fact]
    public async Task AMissingHeading_IsReported()
    {
        var pane = await RenderWithNoteAsync();

        _ = pane.InvokeAsync(() => pane.Instance.FollowLink("#nowhere"));

        pane.WaitForAssertion(() => Assert.Equal("Heading Not Found", Dialogs.Current?.Title));
        await pane.InvokeAsync(Dialogs.Cancel);
        Assert.DoesNotContain(editorObject.Invocations, invocation => invocation.Identifier == "reveal");
    }

    [Fact]
    public async Task Disposing_StopsHandlingPreviewLinks()
    {
        await RenderWithNoteAsync();

        await DisposeComponentsAsync();

        Assert.Contains(JSInterop.Invocations, invocation => invocation.Identifier == "dispose");
    }

    // What the editor and the note's shared text both hold.
    private void ShowText(string text)
    {
        getText.SetResult(text);
        Type(Note, text);
    }

    private IEnumerable<JSRuntimeInvocation> AppliedEdits() =>
        editorObject.Invocations.Where(invocation => invocation.Identifier == "applyEdit");

    [Fact]
    public async Task ToggleSpellcheck_WritesTheOppositeIntoTheNotesFrontMatter()
    {
        var pane = await RenderWithNoteAsync();

        await pane.InvokeAsync(pane.Instance.ToggleSpellcheckAsync);
        ShowText("---\nspellcheck: false\n---\nBody");
        await pane.InvokeAsync(pane.Instance.ToggleSpellcheckAsync);

        var edits = AppliedEdits().Select(invocation => (TextEdit)invocation.Arguments[0]!).ToList();
        Assert.Equal("---\nspellcheck: false\n---\n", edits[0].Insert);
        Assert.Equal("true", edits[1].Insert);
    }

    [Fact]
    public async Task EditorState_ShowsWhetherTheNoteIsChecked()
    {
        var pane = await RenderWithNoteAsync();
        editorObject.Setup<EditorSnapshot>("snapshot").SetResult(new EditorSnapshot("---\nspellcheck: false\n---\n", 0, 0, 0, 0, true));

        Assert.False((await pane.InvokeAsync(pane.Instance.GetEditorStateAsync)).Spellcheck);
    }

    [Fact]
    public async Task AProjectChange_WarnsWhenTheNoteHasItsOwnSetting_AndOffersToRemoveIt()
    {
        var pane = await RenderWithNoteAsync();
        ShowText("---\nspellcheck: true\n---\nBody");

        await pane.InvokeAsync(() => SettingsEditor().SetAsync(SettingDefinitions.Spellcheck, "false"));

        pane.WaitForAssertion(() => Assert.Contains("has its own spellcheck setting", pane.Find(".note-notice").TextContent));
        pane.Find(".note-notice-action").Click();

        pane.WaitForAssertion(() => Assert.Empty(pane.FindAll(".note-notice")));
        Assert.Equal(new TextEdit(0, 25, ""), Assert.Single(AppliedEdits()).Arguments[0]);
    }

    [Fact]
    public async Task TheNotice_OnlyShowsWhenTheNotesValueDiffers_AndCanBeDismissed()
    {
        var pane = await RenderWithNoteAsync();
        var settings = SettingsEditor();

        await pane.InvokeAsync(() => settings.SetAsync(SettingDefinitions.Spellcheck, "false"));
        Assert.Empty(pane.FindAll(".note-notice"));

        ShowText("---\nspellcheck: true\n---\nBody");
        await pane.InvokeAsync(() => settings.SetAsync(SettingDefinitions.Spellcheck, "true"));
        Assert.Empty(pane.FindAll(".note-notice"));

        await pane.InvokeAsync(() => settings.SetAsync(SettingDefinitions.Spellcheck, "false"));
        pane.WaitForAssertion(() => pane.Find(".note-notice-close").Click());

        Assert.Empty(pane.FindAll(".note-notice"));
        Assert.Empty(AppliedEdits());
    }

    [Fact]
    public async Task AMovedTab_StartsAtItsPlacement_InTheSameMode()
    {
        tab = await OpenNoteTabAsync("note.md", NoteText);
        tab.StartPlacement = new TabPlacement(Anchor: 3, Head: 5, Top: 2, IsPreview: true, PreviewScrollTop: 40);

        var pane = RenderPane(tab);

        Assert.True(pane.Instance.IsPreview);
        Assert.NotNull(pane.Find(".preview h1"));
        Assert.Null(tab.StartPlacement);
        var create = Assert.Single(JSInterop.Invocations, invocation => invocation.Identifier == "createEditor");
        var options = create.Arguments[3]!;
        Assert.Equal(new MarkdownEditor.EditorPlacement(3, 5, 2), options.GetType().GetProperty("placement")!.GetValue(options));
        pane.WaitForAssertion(() =>
        {
            var scroll = Assert.Single(previewModule.Invocations, invocation => invocation.Identifier == "scrollTo");
            Assert.Equal(40d, scroll.Arguments[1]);
        });
    }

    [Fact]
    public async Task ATabReopenedBehindAnother_ScrollsItsPreviewOnceShown_AndReportsThatPlaceUntilThen()
    {
        editorObject.Setup<MarkdownEditor.EditorPlacement>("placement").SetResult(new MarkdownEditor.EditorPlacement(3, 5, 2));
        tab = await OpenNoteTabAsync("note.md", NoteText);
        tab.StartPlacement = new TabPlacement(Anchor: 3, Head: 5, Top: 2, IsPreview: true, PreviewScrollTop: 40);

        var pane = RenderPane(tab, isActive: false);

        Assert.DoesNotContain(previewModule.Invocations, invocation => invocation.Identifier == "scrollTo");
        Assert.Equal(new TabPlacement(3, 5, 2, IsPreview: true, 40), await pane.InvokeAsync(pane.Instance.GetPlacementAsync));
        pane.Render(parameters => parameters.Add(shown => shown.IsVisible, true).Add(shown => shown.IsActive, true));
        pane.WaitForAssertion(() => Assert.Single(previewModule.Invocations, invocation => invocation.Identifier == "scrollTo"));
    }

    [Fact]
    public async Task ATabShownByASingleClickInTheExplorer_LeavesFocusAlone_OnlyThatOnce()
    {
        tab = await OpenNoteTabAsync("note.md", NoteText);
        tab.LeavesFocus = true;
        var pane = RenderPane(tab, isActive: false);
        pane.WaitForAssertion(() => Assert.Contains(JSInterop.Invocations, invocation => invocation.Identifier == "createEditor"));

        pane.Render(parameters => parameters.Add(shown => shown.IsVisible, true).Add(shown => shown.IsActive, true));
        Assert.False(tab.LeavesFocus);
        Assert.DoesNotContain(editorObject.Invocations, invocation => invocation.Identifier == "focus");

        pane.Render(parameters => parameters.Add(shown => shown.IsActive, false));
        pane.Render(parameters => parameters.Add(shown => shown.IsActive, true));
        pane.WaitForAssertion(() => Assert.Contains(editorObject.Invocations, invocation => invocation.Identifier == "focus"));
    }

    [Fact]
    public async Task ItsPlacement_IsTheEditorsWithTheModeAndPreviewScroll_ForNotesOnly()
    {
        editorObject.Setup<MarkdownEditor.EditorPlacement>("placement").SetResult(new MarkdownEditor.EditorPlacement(4, 6, 1));
        previewModule.Setup<double>("scrollTopOf", _ => true).SetResult(25);
        var pane = await RenderWithNoteAsync();
        pane.WaitForAssertion(() => Assert.Contains(JSInterop.Invocations, invocation => invocation.Identifier == "createEditor"));

        Assert.Equal(new TabPlacement(4, 6, 1, IsPreview: false, 0), await pane.InvokeAsync(pane.Instance.GetPlacementAsync));
        await pane.InvokeAsync(pane.Instance.TogglePreviewAsync);
        Assert.Equal(new TabPlacement(4, 6, 1, IsPreview: true, 25), await pane.InvokeAsync(pane.Instance.GetPlacementAsync));

        await pane.InvokeAsync(() => Workspace.NewTab());
        var page = RenderPane(Workspace.ActiveTab!);
        Assert.Null(await page.InvokeAsync(page.Instance.GetPlacementAsync));
    }
}
