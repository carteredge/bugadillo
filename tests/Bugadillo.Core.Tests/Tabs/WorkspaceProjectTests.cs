using System.Text;
using Bugadillo.Core.Projects;
using Bugadillo.Core.Sessions;
using Bugadillo.Core.Settings;
using Bugadillo.Core.Tabs;
using Bugadillo.Tests.Fakes;
using static Bugadillo.Tests.Fakes.WorkspaceHarness;

namespace Bugadillo.Core.Tests.Tabs;

public sealed class WorkspaceProjectTests : IAsyncLifetime
{
    private readonly List<WorkspaceHarness> harnesses = [];
    private WorkspaceHarness harness = null!;
    private string project = null!;
    private string other = null!;

    private Workspace Workspace => harness.Workspace;

    public async Task InitializeAsync()
    {
        harness = await WorkspaceHarness.CreateAsync(notesFolderIsProject: false);
        harnesses.Add(harness);
        harness.Restore.TakeWindows();
        await harness.StartAsync();
        project = Path.Combine(harness.Notes.Path, "Project");
        other = Path.Combine(harness.Notes.Path, "Other");
        Directory.CreateDirectory(Path.Combine(project, "Sub"));
        Directory.CreateDirectory(other);
    }

    public Task DisposeAsync()
    {
        foreach (var opened in Enumerable.Reverse(harnesses))
        {
            opened.Dispose();
        }

        return Task.CompletedTask;
    }

    private static async Task<string> WriteAsync(string folder, string name, string text)
    {
        var path = Path.Combine(folder, name);
        await File.WriteAllTextAsync(path, text, new UTF8Encoding(false));
        return path;
    }

    private string[] TabTitles => Workspace.AllTabs.Select(tab => tab.Title).ToArray();

    [Fact]
    public async Task OpenFolder_OpensTheChosenFolder_InTheExplorer_AndAddsItToTheRecentProjects()
    {
        harness.FileDialogs.FolderAnswers.Enqueue(project);

        await Workspace.OpenProjectAsync();

        Assert.Equal(ProjectPaths.Normalize(project), Workspace.ProjectRoot);
        Assert.Equal(Workspace.ProjectRoot, harness.Explorer.Root);
        Assert.Equal([ProjectPaths.Normalize(project)], harness.Projects.Roots);
        Assert.Equal([ProjectPaths.Normalize(project)], Workspace.RecentProjects);
        Assert.Equal(["New Tab"], TabTitles);
    }

    [Fact]
    public async Task CancelingTheFolderPicker_ChangesNothing()
    {
        await Workspace.OpenProjectAsync();

        Assert.Null(Workspace.ProjectRoot);
        Assert.Empty(Workspace.RecentProjects);
    }

    [Fact]
    public async Task OpeningAFolder_ClosesTheTabs_AskingAboutUnsavedNotes_AndCancelStopsIt()
    {
        await harness.OpenAsync(await WriteAsync(other, "a.md", "# A"));
        Type(harness.Note, "# A changed");
        harness.Answers.Then("cancel");

        Assert.False(await Workspace.OpenProjectAsync(project));
        Assert.Null(Workspace.ProjectRoot);
        Assert.Equal(["A"], TabTitles);

        harness.Answers.Then("dontSave");
        Assert.True(await Workspace.OpenProjectAsync(project));
        Assert.Equal(["New Tab"], TabTitles);
        Assert.Equal(["Unsaved Changes", "Unsaved Changes"], harness.Answers.Shown.Select(shown => shown.Title));
    }

    [Fact]
    public async Task NotesInTheProject_UseItsRootsSettings_AndOthersUseProgramSettingsOnly()
    {
        await WriteAsync(project, ProjectFile.FileName, "notes:\n  lowestTitleHeadingLevel: 1\n");
        await WriteAsync(other, ProjectFile.FileName, "notes:\n  lowestTitleHeadingLevel: 1\n");
        var inside = await harness.OpenAsync(await WriteAsync(Path.Combine(project, "Sub"), "in.md", "## Inside"));
        var outside = await harness.OpenAsync(await WriteAsync(other, "out.md", "## Outside"));
        Assert.Equal((null, "Inside", "Outside"), (inside.ProjectRoot, inside.Title, outside.Title));

        var second = harness.OpenAnotherWindow();
        harnesses.Add(second);
        await second.StartAsync();
        await second.Workspace.OpenProjectAsync(project);

        Assert.Equal(ProjectPaths.Normalize(project), inside.ProjectRoot);
        Assert.Equal("in", inside.Title);
        Assert.Equal("Outside", outside.Title);
        Assert.True(Bugadillo.Core.Spelling.SpellChecker.CanAddToProject(inside));
        Assert.False(Bugadillo.Core.Spelling.SpellChecker.CanAddToProject(outside));
        Assert.Null(await outside.ProjectFileAsync());
    }

    [Fact]
    public async Task SavingANoteInTheProject_CreatesTheProjectFile_IfItHasNone()
    {
        await Workspace.OpenProjectAsync(project);
        var note = await harness.OpenAsync(await WriteAsync(Path.Combine(project, "Sub"), "a.md", "# A"));
        Type(note, "# A changed");

        Assert.True(await note.SaveAsync());

        Assert.Equal("version: 1\n", await File.ReadAllTextAsync(ProjectFile.In(project)));
        Assert.NotNull(note.Project);
        Type(note, "# A again");
        await File.WriteAllTextAsync(ProjectFile.In(project), "title: Kept\n");
        Assert.True(await note.SaveAsync());
        Assert.Equal("title: Kept\n", await File.ReadAllTextAsync(ProjectFile.In(project)));
    }

    [Fact]
    public async Task AProjectFileThatCantBeCreated_IsLoggedAndTheSaveStillSucceeds()
    {
        await Workspace.OpenProjectAsync(project);
        var note = await harness.OpenAsync(await WriteAsync(project, "a.md", "# A"));
        Directory.CreateDirectory(ProjectFile.In(project));
        Type(note, "# A changed");

        Assert.True(await note.SaveAsync());

        Assert.True(Directory.Exists(ProjectFile.In(project)));
    }

    [Fact]
    public async Task ANoteSavedOutsideEveryProject_CreatesNoProjectFile()
    {
        var note = await harness.OpenAsync(await WriteAsync(other, "a.md", "# A"));
        Type(note, "# A changed");

        Assert.True(await note.SaveAsync());

        Assert.False(File.Exists(ProjectFile.In(other)));
    }

    [Fact]
    public async Task ClosingTheFolder_RemembersItsWindow_AndOpeningItAgainBringsItBack()
    {
        await Workspace.OpenProjectAsync(project);
        var a = await WriteAsync(Path.Combine(project, "Sub"), "a.md", "# A");
        var b = await WriteAsync(project, "b.md", "# B");
        await harness.OpenAsync(a);
        await harness.OpenAsync(b);
        Workspace.Split(Workspace.ActiveTab!, SplitSide.Right);
        harness.Explorer.Toggle(Path.Combine(project, "Sub"));
        Workspace.ReadPlacement = tab => Task.FromResult<TabPlacement?>(new TabPlacement(1, 1, 0, false, 0));

        Assert.True(await Workspace.CloseProjectAsync());
        Assert.Null(Workspace.ProjectRoot);
        Assert.Empty(harness.Projects.Roots);
        Assert.Equal(["New Tab"], TabTitles);
        var saved = await ProjectStateFile.For(harness.AppData.Path, project).ReadAsync();
        Assert.Null(saved!.Frame);
        Assert.Null(saved.DesktopId);
        Assert.Equal(["Sub"], saved.ExpandedFolders);

        await Workspace.OpenRecentProjectAsync(project);

        Assert.Equal(2, Workspace.Groups.Count);
        Assert.Equal(["A", "B", "B"], TabTitles);
        Assert.Equal("B", Workspace.ActiveTab!.Title);
        Assert.True(harness.Explorer.IsExpanded(Path.Combine(project, "Sub")));
        Assert.Equal(new TabPlacement(1, 1, 0, false, 0), Workspace.Groups[0].Tabs[0].StartPlacement);
    }

    [Fact]
    public async Task ReopeningAProject_ListsItsNotesThatAreGone()
    {
        await Workspace.OpenProjectAsync(project);
        var gone = await WriteAsync(project, "gone.md", "# Gone");
        await harness.OpenAsync(gone);
        await Workspace.CloseProjectAsync();
        File.Delete(gone);

        await Workspace.OpenProjectAsync(project);

        Assert.Equal(["New Tab"], TabTitles);
        var message = harness.Answers.Shown.Last();
        Assert.Equal("Some Files Couldn't Be Reopened", message.Title);
        Assert.Equal([gone], message.ListItems);
    }

    [Fact]
    public async Task OpeningAnotherFolder_ReplacesTheOneOpen()
    {
        await Workspace.OpenProjectAsync(project);
        await harness.OpenAsync(await WriteAsync(project, "a.md", "# A"));

        await Workspace.OpenProjectAsync(other);

        Assert.Equal(ProjectPaths.Normalize(other), Workspace.ProjectRoot);
        Assert.Equal([ProjectPaths.Normalize(other)], harness.Projects.Roots);
        Assert.Equal([ProjectPaths.Normalize(other), ProjectPaths.Normalize(project)], Workspace.RecentProjects);
        Assert.NotNull(await ProjectStateFile.For(harness.AppData.Path, project).ReadAsync());
    }

    [Fact]
    public async Task AFolderOpenInAnotherWindow_BringsThatWindowToTheFront_AndLeavesThisOne()
    {
        await Workspace.OpenProjectAsync(project);
        var second = harness.OpenAnotherWindow();
        harnesses.Add(second);
        await second.StartAsync();

        Assert.True(await second.Workspace.OpenProjectAsync(project + Path.DirectorySeparatorChar));

        Assert.Equal(1, harness.Window.BroughtToFront);
        Assert.Null(second.Workspace.ProjectRoot);
        Assert.Equal(0, second.Window.BroughtToFront);
    }

    [Fact]
    public async Task ARecentProjectThatsGone_IsRemoved_WithAMessage()
    {
        await Workspace.OpenProjectAsync(project);
        await Workspace.CloseProjectAsync();
        Directory.Delete(project, recursive: true);

        await Workspace.OpenRecentProjectAsync(project);

        Assert.Empty(Workspace.RecentProjects);
        Assert.Equal("Project Not Found", harness.Answers.Shown.Single().Title);
        Assert.Null(Workspace.ProjectRoot);
    }

    [Fact]
    public async Task ClearRecentProjects_EmptiesTheList()
    {
        await Workspace.OpenProjectAsync(project);

        await Workspace.ClearRecentProjectsAsync();

        Assert.Empty(Workspace.RecentProjects);
        Assert.Contains(UserData.RecentProjectsKey, await File.ReadAllTextAsync(harness.UserData.State.Path));
    }

    [Fact]
    public async Task ClosingAWindowWithNoFolder_ClosesItsTabs_AndClosingAWindowWithOne_LetsGoOfIt()
    {
        await harness.OpenAsync(await WriteAsync(other, "a.md", "# A"));
        Assert.True(await Workspace.CloseProjectAsync());
        Assert.Equal(["New Tab"], TabTitles);

        await Workspace.OpenProjectAsync(project);
        var note = await harness.OpenAsync(await WriteAsync(project, "a.md", "# A"));
        var second = harness.OpenAnotherWindow();
        harnesses.Add(second);
        await second.StartAsync();
        await second.OpenAsync(note.NotePath!);

        Workspace.Dispose();
        await Task.Delay(50);

        Assert.Empty(harness.Projects.Roots);
        Assert.Null(note.ProjectRoot);
    }

    [Theory]
    [InlineData("a.md", "a", false)]
    [InlineData("b.markdown", "b", false)]
    [InlineData("c.TXT", "c.TXT", true)]
    public async Task FilesWithText_OpenInTheEditor_TextFilesAsPlainText(string name, string title, bool plain)
    {
        await Workspace.OpenProjectAsync(project);

        await Workspace.OpenFromExplorerAsync(await WriteAsync(project, name, "text"));

        Assert.Equal((title, plain), (Workspace.ActiveNote!.Title, Workspace.ActiveNote.IsPlainText));
        Assert.Empty(harness.Shell.Opened);
    }

    [Fact]
    public async Task TheProjectFile_CanBeEditedAsPlainText_BesideItsSettings_AndSavingItRefreshesThem()
    {
        var projectFile = await WriteAsync(project, ProjectFile.FileName, "notes:\n  lowestTitleHeadingLevel: 2\n");
        await Workspace.OpenProjectAsync(project);
        Assert.True(Workspace.OpensScreen(projectFile));
        Assert.False(Workspace.OpensScreen(await WriteAsync(project, "index.yaml", "")));
        await Workspace.OpenFromExplorerAsync(projectFile);
        var settings = Workspace.ActiveTab!.Document!;

        Assert.True(await Workspace.EditAsPlainTextAsync(projectFile));

        var text = Workspace.ActiveNote!;
        Assert.NotSame(settings, text);
        Assert.Equal(("project.bdproj", true), (text.Title, text.IsPlainText));
        Assert.Same(text, harness.OpenNotes.Find(projectFile));
        Type(text, "notes:\n  lowestTitleHeadingLevel: 3\n");
        Assert.True(await text.SaveAsync());
        await harness.SettleAsync();
        Assert.Equal(3, settings.Settings.LowestTitleHeadingLevel);
    }

    [Fact]
    public async Task SystemFiles_OnlySelectOnASingleClick_AndOpenTheirScreenOrAsPlainText()
    {
        await WriteAsync(project, ProjectFile.FileName, "title: P\n");
        var yaml = await WriteAsync(project, "index.yaml", "a: 1\n");
        Directory.CreateDirectory(Path.Combine(project, ".bdproj"));
        var words = await WriteAsync(Path.Combine(project, ".bdproj"), "dictionary.txt", "word\n");
        var other = await WriteAsync(Path.Combine(project, ".bdproj"), "cache.bin", "x");
        await Workspace.OpenProjectAsync(project);
        var before = TabTitles;

        foreach (var path in new[] { ProjectFile.In(project), yaml, words, other })
        {
            await Workspace.OpenFromExplorerAsync(path, soft: true);
        }

        Assert.Equal(before, TabTitles);
        await Workspace.OpenFromExplorerAsync(ProjectFile.In(project));
        Assert.Equal(TabKind.ProjectSettings, Workspace.ActiveTab!.Kind);
        Assert.True(Workspace.ActiveTab.Document!.IsProjectSettings);
        await Workspace.OpenFromExplorerAsync(yaml);
        Assert.Equal(("index.yaml", true, false), (Workspace.ActiveNote!.Title, Workspace.ActiveNote.IsPlainText, Workspace.ActiveTab!.IsSoft));
        await Workspace.OpenFromExplorerAsync(words);
        Assert.Equal("dictionary.txt", Workspace.ActiveNote!.Title);
        await Workspace.OpenFromExplorerAsync(other);
        Assert.Equal([other], harness.Shell.Opened);
    }

    [Fact]
    public async Task OtherFiles_OpenInTheirWindowsApp_AndAFolderOpensNothing()
    {
        await Workspace.OpenProjectAsync(project);
        var image = await WriteAsync(project, "map.png", "png");

        await Workspace.OpenFromExplorerAsync(image);
        await Workspace.OpenFromExplorerAsync(Path.Combine(project, "Sub"));
        harness.Shell.Succeeds = false;
        await Workspace.OpenFromExplorerAsync(image);

        Assert.Equal([image, image], harness.Shell.Opened);
        Assert.Equal("Couldn't Open Link", harness.Answers.Shown.Single().Title);
        Assert.Equal(["New Tab"], TabTitles);
    }

    [Theory]
    [InlineData("cancel", false)]
    [InlineData("run", true)]
    public async Task AProgram_AsksBeforeRunning(string answer, bool runs)
    {
        await Workspace.OpenProjectAsync(project);
        var program = await WriteAsync(project, "build.bat", "@echo off");
        harness.Answers.Then(answer);

        await Workspace.OpenFromExplorerAsync(program);

        var question = harness.Answers.Shown.Single();
        Assert.Equal("Run a Program?", question.Title);
        Assert.Contains("trust where this project came from", question.Message);
        Assert.Equal(runs, harness.Shell.Opened.Contains(program));
    }

    [Fact]
    public async Task TheSession_RecordsTheWindowsFolder_AndItsExpandedFolders()
    {
        await Workspace.OpenProjectAsync(project);
        harness.Explorer.Toggle(Path.Combine(project, "Sub"));

        await harness.Recorder.SaveAsync();

        var window = Assert.Single((await harness.SessionFile.ReadAsync()).Session!.Windows);
        Assert.Equal(ProjectPaths.Normalize(project), window.Project);
        Assert.Equal(["Sub"], window.ExpandedFolders);
        Assert.Equal(["Sub"], (await ProjectStateFile.For(harness.AppData.Path, project).ReadAsync())!.ExpandedFolders);
    }

    [Fact]
    public async Task AReopenedWindow_OpensItsFolderBeforeItsNotes_AndAFolderThatsGoneIsListed()
    {
        await WriteAsync(project, ProjectFile.FileName, "notes:\n  lowestTitleHeadingLevel: 1\n");
        var note = await WriteAsync(project, "a.md", "## A");
        var gone = Path.Combine(harness.Notes.Path, "Gone");
        var session = new SavedSession(
        [
            new SavedWindow(new SavedGroup([new SavedTab(TabKind.Note, note)], 0), 0, Project: project, ExpandedFolders: ["Sub"]),
            new SavedWindow(new SavedGroup([new SavedTab(TabKind.NewTab)], 0), 0, Project: gone),
        ]);
        var reopened = await WorkspaceHarness.CreateAsync(session: session, notesFolderIsProject: false);
        harnesses.Add(reopened);
        var windows = reopened.Restore.TakeWindows();
        var second = reopened.OpenAnotherWindow();
        harnesses.Add(second);

        var first = reopened.StartAsync(restored: windows[0]);
        await second.StartAsync(restored: windows[1]);
        await first;

        Assert.Equal(ProjectPaths.Normalize(project), reopened.Workspace.ProjectRoot);
        Assert.True(reopened.Explorer.IsExpanded(Path.Combine(project, "Sub")));
        Assert.Equal("a", reopened.Note.Title);
        Assert.Null(second.Workspace.ProjectRoot);
        Assert.Equal([gone], reopened.Answers.Shown.Single().ListItems);
    }

    [Fact]
    public async Task AProjectsStateThatCantBeWritten_IsLogged()
    {
        await Workspace.OpenProjectAsync(project);
        Directory.CreateDirectory(ProjectStateFile.For(harness.AppData.Path, project).Path);

        Assert.True(await Workspace.CloseProjectAsync());
        await Workspace.OpenProjectAsync(project);

        Assert.Equal(["New Tab"], TabTitles);
    }
}
