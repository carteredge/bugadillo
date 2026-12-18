using Bugadillo.Core.Documents;
using Bugadillo.Core.Projects;
using Bugadillo.Core.Settings;
using Bugadillo.Tests.Fakes;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;

namespace Bugadillo.UI.Tests;

public sealed class ProjectSettingsPageTests : UiTestContext
{
    private NoteDocument note = null!;
    private int closes;

    private async Task<IRenderedComponent<ProjectSettingsPage>> RenderWithNoteAsync()
    {
        note = (await OpenNoteTabAsync("note.md", "note")).Document!;
        return Render<ProjectSettingsPage>(parameters => parameters
            .Add(page => page.Note, note)
            .Add(page => page.OnClose, () => closes++));
    }

    private string ProjectPath => UserFolder.File(ProjectFile.FileName);

    [Fact]
    public async Task ShowsEachSettingBySection()
    {
        var page = await RenderWithNoteAsync();

        Assert.Equal(["Notes", "Saving", "Footnotes", "Clear Formatting", "Spellcheck"], page.FindAll(".settings-section").Select(heading => heading.TextContent));
        Assert.Equal(17, page.FindAll(".setting").Count);
        Assert.Equal(15, page.FindAll(".setting-description").Count);
        Assert.Contains("no project file yet", page.Find(".settings-location").TextContent);
        Assert.True(page.Find(".settings-restore").HasAttribute("disabled"));
    }

    [Fact]
    public async Task UnsetSettings_ShowTheirDefaults()
    {
        var page = await RenderWithNoteAsync();

        Assert.Equal("Default: Off", page.Find("#setting-saving-autoSave").Closest(".setting")!.QuerySelector(".setting-default")!.TextContent);
        Assert.Equal("Default: 1000", page.Find("#setting-saving-delayMilliseconds").Closest(".setting")!.QuerySelector(".setting-default")!.TextContent);
        var delay = page.Find("#setting-saving-delayMilliseconds");
        Assert.Equal("", delay.GetAttribute("value"));
        Assert.Equal("1000", delay.GetAttribute("placeholder"));
        var separator = page.Find("#setting-clearFormatting-tableCellSeparator");
        Assert.Equal("", separator.GetAttribute("value"));
        Assert.Equal("Default (Single Space)", separator.QuerySelector("option")!.TextContent);
        Assert.Null(separator.Closest(".setting")!.QuerySelector(".setting-default"));
    }

    [Fact]
    public async Task ChangingASetting_WritesTheProjectFile_AndDefaultRemovesIt()
    {
        var page = await RenderWithNoteAsync();

        await page.InvokeAsync(() => page.Find("#setting-saving-autoSave").Change(true));
        await page.InvokeAsync(() => page.Find("#setting-footnotes-onDelete").Change("delete"));
        await page.InvokeAsync(() => page.Find("#setting-saving-delayMilliseconds").Change("2000"));

        page.WaitForAssertion(() => Assert.Equal("2000", page.Find("#setting-saving-delayMilliseconds").GetAttribute("value")));
        Assert.Equal(ProjectPath, page.Find(".settings-location").TextContent);
        Assert.Equal("delete", page.Find("#setting-footnotes-onDelete").GetAttribute("value"));
        page.WaitForAssertion(() => Assert.Contains("onDelete: delete", File.ReadAllText(ProjectPath)));
        Assert.False(page.Find(".settings-restore").HasAttribute("disabled"));

        await page.InvokeAsync(() => page.Find("#setting-footnotes-onDelete").Change(""));
        page.WaitForAssertion(() => Assert.Equal("", page.Find("#setting-footnotes-onDelete").GetAttribute("value")));
        await page.InvokeAsync(() => page.Find("#setting-saving-delayMilliseconds").Change(" "));
        page.WaitForAssertion(() => Assert.Equal("", page.Find("#setting-saving-delayMilliseconds").GetAttribute("value")));
        await page.InvokeAsync(() => page.Find("#setting-saving-autoSave").Change(false));
        page.WaitForAssertion(() => Assert.True(page.Find(".settings-restore").HasAttribute("disabled")));

        // The page updates before the last write to the file finishes.
        page.WaitForAssertion(() => Assert.Equal("version: 1\n", File.ReadAllText(ProjectPath)));
    }

    [Fact]
    public async Task ChoosingTheDefaultsValue_IsShownAsDefault()
    {
        var page = await RenderWithNoteAsync();

        await page.InvokeAsync(() => page.Find("#setting-clearFormatting-tableCellSeparator").Change("space"));
        await page.InvokeAsync(() => page.Find("#setting-saving-delayMilliseconds").Change("01000"));

        Assert.Equal("", page.Find("#setting-clearFormatting-tableCellSeparator").GetAttribute("value"));
        Assert.Equal("", page.Find("#setting-saving-delayMilliseconds").GetAttribute("value"));
        Assert.False(File.Exists(ProjectPath));
    }

    [Fact]
    public async Task AValueThatDoesntTake_IsShownAsItWas()
    {
        var page = await RenderWithNoteAsync();

        await page.InvokeAsync(() => page.Find("#setting-saving-delayMilliseconds").Change("5"));
        await page.InvokeAsync(() => page.Find("#setting-saving-delayMilliseconds").Change((object?)null));

        Assert.Equal("", page.Find("#setting-saving-delayMilliseconds").GetAttribute("value"));
        Assert.False(File.Exists(ProjectPath));
    }

    [Fact]
    public async Task ACheckboxChangeThatDoesntTake_IsShownAsItWas()
    {
        await File.WriteAllTextAsync(ProjectPath, "[");
        var page = await RenderWithNoteAsync();

        await page.InvokeAsync(() => page.Find("#setting-saving-autoSave").Change(true));
        Dialogs.Complete("ok");

        page.WaitForAssertion(() => Assert.False(page.Find("#setting-saving-autoSave").HasAttribute("checked")));
    }

    [Fact]
    public async Task SettingsFromTheApp_AreTheDefaults()
    {
        var userData = Services.GetRequiredService<UserData>();
        userData.Settings.Set(SettingDefinitions.LineEnding, "crlf");
        var page = await RenderWithNoteAsync();

        var lineEnding = page.Find("#setting-saving-lineEnding");
        Assert.Equal("", lineEnding.GetAttribute("value"));
        Assert.Equal("Default (CRLF (older Windows tools))", lineEnding.QuerySelector("option")!.TextContent);
        Assert.True(page.Find(".settings-restore").HasAttribute("disabled"));
    }

    [Fact]
    public async Task RestoreAllDefaults_AsksFirst_ThenRemovesEverySetting()
    {
        var page = await RenderWithNoteAsync();
        await page.InvokeAsync(() => page.Find("#setting-saving-autoSave").Change(true));
        await page.InvokeAsync(() => page.Find("#setting-saving-delayMilliseconds").Change("2000"));

        // The changes write the project file in the background, so each step waits for the last.
        page.WaitForAssertion(() => Assert.Contains("2000", File.ReadAllText(ProjectPath)));
        await page.InvokeAsync(() => page.Find(".settings-restore").Click());
        page.WaitForAssertion(() => Assert.Equal("Restore All Defaults", Dialogs.Current?.Title));
        await page.InvokeAsync(() => Dialogs.Complete("cancel"));
        Assert.Contains("autoSave", await File.ReadAllTextAsync(ProjectPath));

        await page.InvokeAsync(() => page.Find(".settings-restore").Click());
        page.WaitForAssertion(() => Assert.NotNull(Dialogs.Current));
        await page.InvokeAsync(() => Dialogs.Complete("restore"));

        page.WaitForAssertion(() => Assert.True(page.Find(".settings-restore").HasAttribute("disabled")));
        var text = string.Empty;
        page.WaitForAssertion(() => text = File.ReadAllText(ProjectPath));
        Assert.DoesNotContain("autoSave", text);
        Assert.DoesNotContain("delayMilliseconds", text);
        Assert.Equal("", page.Find("#setting-saving-delayMilliseconds").GetAttribute("value"));
    }

    [Fact]
    public async Task EscapeAndTheCloseButton_Close()
    {
        var page = await RenderWithNoteAsync();

        page.Find(".settings-page").KeyDown(new KeyboardEventArgs { Key = "a" });
        page.Find(".settings-page").KeyDown(new KeyboardEventArgs { Key = "Escape" });
        page.Find(".settings-close").Click();

        Assert.Equal(2, closes);
    }

    [Fact]
    public async Task Disposing_StopsListening()
    {
        await RenderWithNoteAsync();

        await DisposeComponentsAsync();

        Assert.Null(Record.Exception(note.ApplySettings));
    }
}
