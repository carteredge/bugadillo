using Bugadillo.Core.Dialogs;
using Bugadillo.Core.Documents;
using Bugadillo.Core.Files;
using Bugadillo.Core.Projects;
using Bugadillo.Core.Sessions;
using Bugadillo.Core.Settings;

namespace Bugadillo.Core.Tabs;

// The window's project: one per window, a folder opened with Open Project/Folder. Opening or closing a project closes
// the window's tabs first (asking about unsaved notes), and the project's own tabs and expanded folders come back from
// the last time it was open. See docs/design.md, "Project explorer".
public sealed partial class Workspace
{
    public ExplorerTree Explorer => explorer;

    public string? ProjectRoot => explorer.Root;

    public IReadOnlyList<string> RecentProjects => userData.State.GetList(UserData.RecentProjectsKey);

    public void BringToFront() => window.BringToFront();

    public async Task OpenProjectAsync()
    {
        if (await fileDialogs.PickFolderToOpenAsync() is { } folder)
        {
            await OpenProjectAsync(folder);
        }
    }

    public async Task OpenRecentProjectAsync(string folder)
    {
        if (!Directory.Exists(folder))
        {
            await RemoveRecentProjectAsync(folder);
            await dialogs.ShowAsync(FileDialogs.ProjectNotFound(folder));
            return;
        }

        await OpenProjectAsync(folder);
    }

    public Task RemoveRecentProjectAsync(string folder) => SetRecentProjectsAsync(RecentItems.Remove(RecentProjects, folder));

    public Task ClearRecentProjectsAsync() => SetRecentProjectsAsync([]);

    // Opens a project in this window, in place of the one open here. A project open in another window brings that
    // window to the front instead, leaving this one as it was. False if canceled while closing the tabs.
    public async Task<bool> OpenProjectAsync(string folder)
    {
        if (windows.All.FirstOrDefault(other => other.ProjectRoot is { } open && ProjectPaths.Same(open, folder)) is { } showing)
        {
            showing.BringToFront();
            return true;
        }

        if (!await LeaveProjectAsync())
        {
            return false;
        }

        await ShowProjectAsync(folder, await ProjectStateFile.For(userData.Folder, folder).ReadAsync());
        await SetRecentProjectsAsync(RecentItems.Add(RecentProjects, ProjectPaths.Normalize(folder), saving.RecentItemLimit));
        return true;
    }

    // False if canceled.
    public Task<bool> CloseProjectAsync() => LeaveProjectAsync();

    // A file opens in the editor (soft-opened for a single click) or in its Windows app; a program or script asks
    // first. A folder does nothing (its folder view will open once views exist). Project data isn't soft-opened: the
    // project's file opens Project Settings, and a text file with no screen of its own opens as plain text (the
    // engineer's choices).
    public async Task OpenFromExplorerAsync(string path, bool soft = false)
    {
        if (Directory.Exists(path) || (soft && ExplorerItemKinds.IsProjectData(path)))
        {
            return;
        }

        if (OpensScreen(path))
        {
            await ShowProjectSettingsAsync(ProjectRoot!);
            return;
        }

        if (ExplorerItemKinds.IsProjectData(path) && ExplorerItemKinds.IsPlainText(path))
        {
            await OpenAsync(path);
            return;
        }

        if (ExplorerItemKinds.OpensInEditor(path))
        {
            await (soft ? OpenSoftAsync(path) : OpenAsync(path));
            return;
        }

        if (NoteLinks.ProgramExtensions.Contains(Path.GetExtension(path)) &&
            !LinkDialogs.ToRunProgram(await dialogs.ShowAsync(LinkDialogs.RunProjectProgram(path))))
        {
            return;
        }

        if (!shell.Open(path))
        {
            await dialogs.ShowAsync(LinkDialogs.CouldNotOpen(path));
        }
    }

    // A system file with a screen of its own: the project's file, which opens Project Settings.
    public bool OpensScreen(string path) => ProjectRoot is { } root && ProjectPaths.Same(path, ProjectFile.In(root));

    // The explorer's Edit As Plain Text, for a system file that otherwise opens its screen: a normal tab in plain mode.
    public Task<bool> EditAsPlainTextAsync(string path) => OpenAsync(path);

    // What to remember of the project for the next time it's opened: the window without its place on the desktop, and
    // with only notes saved to files.
    private SavedWindow? ProjectState() =>
        ProjectRoot is null ? null : Capture(keepUnsaved: false) with { Frame = null, DesktopId = null };

    // Remembers the open project's window, then closes every tab (asking about unsaved notes) and the project. A
    // window with no project just closes its tabs. False if canceled.
    private async Task<bool> LeaveProjectAsync()
    {
        await RefreshPlacementsAsync();
        var leaving = ProjectRoot is { } root ? (Root: root, State: ProjectState()!) : default;
        if (!await CloseAsync(AllTabs.ToList()))
        {
            return false;
        }

        if (leaving.Root is not null)
        {
            await recorder.RecordProjectAsync(leaving.Root, leaving.State);
            LetGoOfProject();
            await notes.RefreshProjectsAsync();
        }

        return true;
    }

    // Opens the project in the explorer, makes it the project of the notes in it, and brings back its saved window, if
    // any. Notes that no longer exist are listed.
    private async Task ShowProjectAsync(string folder, SavedWindow? saved)
    {
        UseProject(folder, saved?.ExpandedFolders);
        await notes.RefreshProjectsAsync();
        if (saved is null)
        {
            return;
        }

        var missing = new List<string>();
        var documents = new List<NoteDocument?>();
        await OpenSavedNotesAsync(saved.Layout, documents, missing);
        ShowRestored(saved, documents);
        if (missing.Count > 0)
        {
            await dialogs.ShowAsync(FileDialogs.CouldNotReopen(missing));
        }
    }

    private void UseProject(string folder, IEnumerable<string>? expandedFolders)
    {
        explorer.Open(folder, expandedFolders ?? []);
        projects.Add(explorer.Root!);
        Changed?.Invoke();
    }

    private void LetGoOfProject()
    {
        if (ProjectRoot is { } root)
        {
            projects.Remove(root);
            explorer.Close();
            Changed?.Invoke();
        }
    }

    private async Task SetRecentProjectsAsync(IReadOnlyList<string> recentProjects)
    {
        userData.State.SetList(UserData.RecentProjectsKey, recentProjects);
        Changed?.Invoke();
        await UserFiles.SaveAsync(userData.State, dialogs, logger);
    }
}
