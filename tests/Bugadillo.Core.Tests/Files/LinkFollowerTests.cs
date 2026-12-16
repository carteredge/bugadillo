using Bugadillo.Core.Files;
using Bugadillo.Core.Tabs;
using Bugadillo.Tests.Fakes;

namespace Bugadillo.Core.Tests.Files;

public sealed class LinkFollowerTests : IAsyncLifetime
{
    private readonly FakeShellLauncher shell = new();
    private WorkspaceHarness harness = null!;
    private LinkFollower links = null!;
    private Tab from = null!;

    private DialogAnswers Answers => harness.Answers;

    private string NotePath => harness.Notes.File("note.md");

    public async Task InitializeAsync()
    {
        harness = await WorkspaceHarness.CreateAsync();
        await harness.StartAsync();
        links = new LinkFollower(harness.Workspace, harness.Dialogs, shell);
        await harness.WriteNoteAsync("note.md", "# Note");
        await harness.OpenAsync(NotePath);
        from = harness.Workspace.ActiveTab!;
    }

    public Task DisposeAsync()
    {
        harness.Dispose();
        return Task.CompletedTask;
    }

    private string Create(string name, string text = "")
    {
        var path = harness.Notes.File(name);
        File.WriteAllText(path, text);
        return path;
    }

    [Fact]
    public async Task WebLinksFilesAndFolders_OpenAsWindowsWould()
    {
        var report = Create("report.pdf");

        Assert.Null(await links.FollowAsync(from, "https://example.com"));
        Assert.Null(await links.FollowAsync(from, "report.pdf"));
        Assert.Null(await links.FollowAsync(from, "."));

        Assert.Equal(["https://example.com/", report, harness.Notes.Path], shell.Opened);
        Assert.Empty(Answers.Shown);
    }

    [Fact]
    public async Task WhatWindowsCantOpen_IsReported()
    {
        shell.Succeeds = false;

        await links.FollowAsync(from, "https://example.com");

        Assert.Equal("Couldn't Open Link", Answers.Shown.Single().Title);
    }

    [Fact]
    public async Task AProgram_RunsOnlyIfTheUserAgrees()
    {
        var program = Create("setup.bat");

        Answers.Then("cancel");
        await links.FollowAsync(from, "setup.bat");
        Assert.Empty(shell.Opened);
        Assert.Contains("setup.bat", Answers.Shown[0].Message);

        Answers.Then("run");
        await links.FollowAsync(from, "setup.bat");
        Assert.Equal([program], shell.Opened);
    }

    [Fact]
    public async Task ANote_OpensInANewTabBesideTheLink_WhichShowsItsHeading()
    {
        var other = Create("other.md", "# Other\n\n## Part\n");
        harness.Workspace.NewTab();
        harness.Workspace.Activate(from);

        var followed = await links.FollowAsync(from, "other.md#part");

        Assert.Equal(other, followed!.Tab.Document!.NotePath);
        Assert.Equal("part", followed.Heading);
        Assert.Equal(1, harness.Workspace.ActiveGroup.IndexOf(followed.Tab));
        Assert.Null(await links.FollowAsync(from, "other.md"));
        Assert.Empty(shell.Opened);
    }

    [Fact]
    public async Task ALinkToTheNoteItself_StaysInItsTab()
    {
        HarnessType("# Changed");

        var followed = await links.FollowAsync(from, "NOTE.md#part");

        Assert.Equal((from, "part"), (followed!.Tab, followed.Heading));
        Assert.Equal("# Changed", from.Document!.Text.Text);
        Assert.Single(harness.Workspace.ActiveGroup.Tabs);
    }

    [Fact]
    public async Task ANoteThatCantBeRead_OpensNothing()
    {
        var other = Create("other.md");
        await using var locked = new FileStream(other, FileMode.Open, FileAccess.Read, FileShare.None);
        Answers.Then("ok");

        Assert.Null(await links.FollowAsync(from, "other.md#part"));
        Assert.Single(harness.Workspace.ActiveGroup.Tabs);
    }

    [Fact]
    public async Task HeadingsInTheSameNote_StayInItsTab_WithoutOpeningAnything()
    {
        var followed = await links.FollowAsync(from, "#intro");

        Assert.Equal((from, "intro"), (followed!.Tab, followed.Heading));
        Assert.Null(await links.FollowAsync(from, "#"));
        Assert.Empty(shell.Opened);
    }

    [Fact]
    public async Task MissingAndUnsupportedLinks_SayWhy()
    {
        Answers.Then("ok").Then("ok");

        await links.FollowAsync(from, "gone.txt");
        await links.FollowAsync(from, "ms-settings:privacy");

        Assert.Equal(["File Not Found", "Link Not Opened"], Answers.Shown.Select(shown => shown.Title));
        Assert.Empty(shell.Opened);
    }

    [Fact]
    public async Task ARelativeLinkInAnUntitledNote_AsksToSaveFirst()
    {
        harness.Workspace.NewNote();
        var untitled = harness.Workspace.ActiveTab!;
        var report = Create("report.pdf");

        Answers.Then(null);
        await links.FollowAsync(untitled, "report.pdf");
        Assert.Empty(shell.Opened);

        harness.FileDialogs.SaveAnswers.Enqueue(harness.Notes.File("saved.md"));
        Answers.Then("saveFirst");
        await links.FollowAsync(untitled, "report.pdf");
        Assert.Equal([report], shell.Opened);
    }

    private void HarnessType(string text) => WorkspaceHarness.Type(from.Document!, text);
}
