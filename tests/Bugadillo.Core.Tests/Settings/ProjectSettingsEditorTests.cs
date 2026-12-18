using System.Text;
using Bugadillo.Core.Dialogs;
using Bugadillo.Core.Display;
using Bugadillo.Core.Documents;
using Bugadillo.Core.Projects;
using Bugadillo.Core.Settings;
using Bugadillo.Tests.Fakes;
using Microsoft.Extensions.Logging.Abstractions;

namespace Bugadillo.Core.Tests.Settings;

public sealed class ProjectSettingsEditorTests : IDisposable
{
    private readonly List<WorkspaceHarness> harnesses = [];
    private WorkspaceHarness harness = null!;

    private DialogAnswers Answers => harness.Answers;

    private string ProjectPath => harness.Notes.File(ProjectFile.FileName);

    // The project file is created before the note opens when a test needs one, so it uses the harness's folder.
    private async Task<(NoteDocument Note, ProjectSettingsEditor Editor)> CreateAsync(string? programSettings = null, bool openNote = true, string? projectFile = null)
    {
        harness = await WorkspaceHarness.CreateAsync(programSettings: programSettings);
        harnesses.Add(harness);
        await harness.StartAsync();
        if (projectFile is not null)
        {
            await File.WriteAllTextAsync(ProjectPath, projectFile);
        }

        if (openNote)
        {
            await harness.OpenAsync(await harness.WriteNoteAsync("note.md", "note"));
        }
        else
        {
            harness.Workspace.NewNote();
        }

        var note = harness.Note;
        return (note, new ProjectSettingsEditor(note, harness.Dialogs, harness.OpenNotes, NullLogger.Instance));
    }
    [Fact]
    public async Task AChangedSetting_CreatesTheProjectFile_AndApplies()
    {
        var (files, settings) = await CreateAsync();

        Assert.True(await settings.SetAsync(SettingDefinitions.FootnoteOnDelete, "Delete"));

        Assert.Equal("version: 1\nfootnotes:\n  onDelete: delete\n", await File.ReadAllTextAsync(ProjectPath));
        Assert.Equal(SettingSource.Project, files.Settings[SettingDefinitions.FootnoteOnDelete].Source);
    }

    [Fact]
    public async Task ASettingSetToWhatItInherits_CreatesNoFile_AndRemovesAnOverride()
    {
        var (files, settings) = await CreateAsync(programSettings: "saving:\n  autoSave: true\n");

        Assert.True(await settings.SetAsync(SettingDefinitions.AutoSave, "true"));
        Assert.False(File.Exists(ProjectPath));

        await settings.SetAsync(SettingDefinitions.AutoSave, "false");
        await settings.SetAsync(SettingDefinitions.AutoSave, "false");
        Assert.Contains("autoSave: false", await File.ReadAllTextAsync(ProjectPath));

        await settings.SetAsync(SettingDefinitions.AutoSave, "true");
        Assert.DoesNotContain("autoSave", await File.ReadAllTextAsync(ProjectPath));
        Assert.Equal(SettingSource.Program, files.Settings[SettingDefinitions.AutoSave].Source);
    }

    [Fact]
    public async Task Reset_RemovesTheOverride_AndDoesNothingWithoutOne()
    {
        var (files, settings) = await CreateAsync();
        Assert.True(await settings.ResetAsync(SettingDefinitions.LineEnding));

        await settings.SetAsync(SettingDefinitions.LineEnding, "crlf");
        await settings.SetAsync(SettingDefinitions.TableCellSeparator, "tab");
        Assert.True(await settings.ResetAsync(SettingDefinitions.LineEnding));
        Assert.True(await settings.ResetAsync(SettingDefinitions.LineEnding));

        Assert.Equal("version: 1\nclearFormatting:\n  tableCellSeparator: tab\n", await File.ReadAllTextAsync(ProjectPath));
        Assert.Equal(SettingSource.BuiltIn, files.Settings[SettingDefinitions.LineEnding].Source);
    }

    [Fact]
    public async Task RestoreAllDefaults_AsksFirst_AndKeepsKeysItDoesntKnow()
    {
        var (files, settings) = await CreateAsync(projectFile: "version: 1\nother: kept\nsaving:\n  autoSave: maybe\n  lineEnding: crlf\n");
        Assert.True(settings.HasProjectSettings);

        Answers.Then("cancel");
        Assert.False(await settings.RestoreAllDefaultsAsync());
        Assert.Equal("Restore All Defaults", Answers.Shown.Single().Title);
        Assert.Contains("lineEnding", await File.ReadAllTextAsync(ProjectPath));

        Answers.Then("restore");
        Assert.True(await settings.RestoreAllDefaultsAsync());

        Assert.Equal("version: 1\nother: kept\n", await File.ReadAllTextAsync(ProjectPath));
        Assert.False(settings.HasProjectSettings);
        Assert.Equal(SettingSource.BuiltIn, files.Settings[SettingDefinitions.LineEnding].Source);
    }

    [Fact]
    public async Task RestoreAllDefaults_WithNothingSet_AsksNothing()
    {
        var (_, settings) = await CreateAsync();

        Assert.False(settings.HasProjectSettings);
        Assert.True(await settings.RestoreAllDefaultsAsync());
        Assert.Empty(Answers.Shown);
    }

    [Fact]
    public async Task AnInvalidValue_ChangesNothing()
    {
        var (_, settings) = await CreateAsync();

        Assert.False(await settings.SetAsync(SettingDefinitions.DelayMilliseconds, "5"));
        Assert.False(File.Exists(ProjectPath));
    }

    [Fact]
    public async Task ANoteWithNoProject_ChangesNothing_WithoutAsking()
    {
        var (files, settings) = await CreateAsync(openNote: false);

        Assert.False(await settings.SetAsync(SettingDefinitions.AutoSave, "true"));

        Assert.Empty(Answers.Shown);
        Assert.False(File.Exists(ProjectPath));
        Assert.False(files.Settings.AutoSave);
    }

    [Fact]
    public async Task ABrokenProjectFile_IsLeftAlone_WithAMessage()
    {
        var (_, settings) = await CreateAsync(projectFile: "[broken");
        Answers.Then("ok").Then("ok");

        Assert.False(await settings.SetAsync(SettingDefinitions.AutoSave, "true"));
        Assert.Equal("Project File Not Changed", Answers.Shown[0].Title);
        Assert.Equal("[broken", await File.ReadAllTextAsync(ProjectPath));
    }

    [Fact]
    public async Task Reset_OnABrokenProjectFile_HasNothingToRemove()
    {
        var (_, settings) = await CreateAsync(projectFile: "[broken");

        Assert.True(await settings.ResetAsync(SettingDefinitions.AutoSave));

        Assert.Empty(Answers.Shown);
        Assert.Equal("[broken", await File.ReadAllTextAsync(ProjectPath));
    }

    [Fact]
    public async Task AProjectFileThatCantBeWritten_IsReloaded()
    {
        var (files, settings) = await CreateAsync();
        await settings.SetAsync(SettingDefinitions.AutoSave, "true");
        await using var locked = new FileStream(ProjectPath, FileMode.Open, FileAccess.Read, FileShare.None);
        Answers.Then("ok");

        Assert.False(await settings.SetAsync(SettingDefinitions.LineEnding, "crlf"));

        Assert.Equal("Couldn't Save Settings", Answers.Shown.Single().Title);
        Assert.Equal(SettingSource.BuiltIn, files.Settings[SettingDefinitions.LineEnding].Source);
    }

    [Fact]
    public async Task OtherOpenNotesInTheProject_PickUpTheChange()
    {
        var (_, settings) = await CreateAsync();
        var sibling = await harness.OpenAsync(await harness.WriteNoteAsync("sibling.md", "sibling"));
        var changes = 0;
        sibling.SpellcheckSettingChanged += () => changes++;

        Assert.True(await settings.SetAsync(SettingDefinitions.Spellcheck, "false"));

        Assert.False(sibling.Settings.Spellcheck);
        Assert.Equal(1, changes);
    }

    public void Dispose()
    {
        foreach (var created in harnesses)
        {
            created.Dispose();
        }
    }
}

public sealed class RememberedPreferencesTests : IDisposable
{
    private readonly TemporaryFolder appData = new();
    private readonly List<string> saved = [];

    private async Task<(RememberedPreferences Preferences, DocumentZoom Zoom, WindowLayout Layout, UserData UserData)> CreateAsync(string settings = "", string state = "")
    {
        await File.WriteAllTextAsync(Path.Combine(appData.Path, "settings.yaml"), settings);
        await File.WriteAllTextAsync(Path.Combine(appData.Path, "state.yaml"), state);
        var userData = await UserData.LoadAsync(appData.Path);
        var zoom = new DocumentZoom(new ZoomSettings());
        var layout = new WindowLayout();
        var preferences = new RememberedPreferences(userData, zoom, layout, file =>
        {
            saved.Add(Path.GetFileName(file.Path));
            return Task.FromResult(true);
        });
        return (preferences, zoom, layout, userData);
    }

    [Fact]
    public async Task Startup_RestoresWhatWasSaved()
    {
        var (preferences, zoom, layout, _) = await CreateAsync("zoom:\n  percent: 130\neditor:\n  wordWrap: false\n", "window:\n  statusBar: false\n");

        Assert.Equal(130, zoom.Percent);
        Assert.False(layout.StatusBarVisible);
        Assert.False(preferences.WordWrap);
        Assert.Empty(saved);
    }

    [Fact]
    public async Task WithNothingSaved_TheDefaultsApply()
    {
        var (preferences, zoom, layout, _) = await CreateAsync();

        Assert.Equal(DocumentZoom.DefaultPercent, zoom.Percent);
        Assert.True(layout.StatusBarVisible);
        Assert.True(preferences.WordWrap);
    }

    [Fact]
    public async Task Changes_AreSaved_UntilDisposed()
    {
        var (preferences, zoom, layout, userData) = await CreateAsync();

        zoom.ZoomIn();
        layout.ToggleStatusBar();
        await preferences.SaveWordWrapAsync(true);
        await preferences.SaveWordWrapAsync(false);

        Assert.Equal(["settings.yaml", "state.yaml", "settings.yaml"], saved);
        Assert.Equal("110", userData.Settings.Get(UserData.ZoomKey));
        Assert.Equal("false", userData.State.Get(UserData.StatusBarKey));
        Assert.False(preferences.WordWrap);

        preferences.Dispose();
        zoom.ZoomIn();
        Assert.Equal(3, saved.Count);
    }

    [Fact]
    public async Task TheExplorersLayout_IsRestored_AndSavedWhenItChanges()
    {
        var (_, _, layout, userData) = await CreateAsync(state: "window:\n  explorer: false\n  explorerWidth: 300\nexplorer:\n  showAllFiles: true\n");
        Assert.Equal((false, 300, true), (layout.ExplorerVisible, layout.ExplorerWidth, layout.ShowAllFiles));

        layout.ToggleExplorer();
        layout.SetExplorerWidth(-5);
        layout.ToggleShowAllFiles();

        Assert.Equal("true", userData.State.Get(UserData.ExplorerKey));
        Assert.Equal("0", userData.State.Get(UserData.ExplorerWidthKey));
        Assert.Equal("false", userData.State.Get(UserData.ShowAllFilesKey));
    }

    public void Dispose() => appData.Dispose();
}
