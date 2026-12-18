using Bugadillo.Core.Documents;
using Bugadillo.Core.Files;
using Bugadillo.Core.Settings;
using Bugadillo.Core.Tabs;
using Microsoft.Extensions.Logging;

namespace Bugadillo.Core.Sessions;

// Keeps session.json up to date while the app runs: shortly after a window or its tabs change, and every so often
// for cursor and scroll positions. A crash or a Windows restart leaves the last recording, with the recovery copies
// of unsaved changes. Closing normally ends the session with a final recording of saved notes only; nothing is
// recorded after that, so the windows closing as the app quits stay in it. Each window with a project open also
// records its project's state (projects/<project-id>/state.json), for opening the project again later.
public sealed class SessionRecorder : IDisposable
{
    private readonly OpenWindows windows;
    private readonly OpenNotes notes;
    private readonly SessionFile file;
    private readonly SessionRestore restore;
    private readonly RecoveryStore recovery;
    private readonly SessionSettings settings;
    private readonly ILogger<SessionRecorder> logger;
    private readonly ITimer delay;
    private readonly ITimer interval;
    private readonly string userDataFolder;
    private readonly Dictionary<string, ProjectStateFile> projectFiles = new(StringComparer.OrdinalIgnoreCase);
    private bool isEnded;

    public SessionRecorder(
        OpenWindows windows,
        OpenNotes notes,
        SessionFile file,
        SessionRestore restore,
        UserData userData,
        SessionSettings settings,
        TimeProvider clock,
        ILogger<SessionRecorder> logger)
    {
        this.windows = windows;
        this.notes = notes;
        this.file = file;
        this.restore = restore;
        this.settings = settings;
        this.logger = logger;
        recovery = new RecoveryStore(userData.RecoveryFolder);
        userDataFolder = userData.Folder;
        delay = clock.CreateTimer(_ => _ = SaveAsync(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        var period = TimeSpan.FromSeconds(Math.Max(settings.CaptureIntervalSeconds, 1));
        interval = clock.CreateTimer(_ => _ = SaveAsync(), null, period, period);
        windows.Added += OnAdded;
        windows.Removed += OnRemoved;
    }

    public bool IsEnded => isEnded;

    // Records the session shortly, so a burst of changes is written once.
    public void RequestSave()
    {
        if (!isEnded)
        {
            delay.Change(TimeSpan.FromMilliseconds(Math.Max(settings.SaveDelayMilliseconds, 0)), Timeout.InfiniteTimeSpan);
        }
    }

    // Records every window as it is now. Nothing is recorded while windows are still reopening, so a crash then
    // doesn't lose the windows not yet back.
    public async Task SaveAsync()
    {
        if (isEnded || !restore.AllWindowsDone.IsCompleted)
        {
            return;
        }

        try
        {
            var captured = new List<(SavedWindow Session, SavedWindow? Project)>();
            foreach (var workspace in windows.All.ToList())
            {
                captured.Add(await workspace.CaptureWithProjectAsync(keepUnsaved: true));
            }

            if (!isEnded)
            {
                await WriteAsync(captured);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            logger.LogError(exception, "Couldn't record the session.");
        }
    }

    // A window leaving its project (opening another project, or closing it) records the project's state as it was.
    public async Task RecordProjectAsync(string root, SavedWindow state)
    {
        try
        {
            await ProjectFile(root).WriteAsync(state);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            logger.LogError(exception, "Couldn't record the state of the project in {Folder}.", root);
        }
    }

    // The app is closing normally, after its unsaved notes were saved or left unsaved: records the notes saved to
    // files, which reopen at the next launch, and the notes whose files are gone, with copies to come back crossed
    // out, and stops recording.
    public async Task EndAsync()
    {
        if (isEnded)
        {
            return;
        }

        var captured = new List<(SavedWindow Session, SavedWindow? Project)>();
        foreach (var workspace in windows.All.ToList())
        {
            captured.Add(await workspace.CaptureWithProjectAsync(keepUnsaved: false));
        }

        Stop();
        await WriteFinalAsync(captured, notes.All.Select(note => note.MissingCopy()).OfType<RecoveryCopy>().ToList());
    }

    // Windows is ending the user's session, and the app may be stopped as soon as this returns: writes a recovery
    // copy of every note's unsaved changes and the session with the positions last read, then stops recording.
    // Called on the UI thread, which waits here, so the writing runs on another thread.
    public void EndNow(TimeSpan timeout)
    {
        if (isEnded)
        {
            return;
        }

        var captured = windows.All.Select(workspace => workspace.CaptureWithProject(keepUnsaved: true)).ToList();
        var copies = notes.All.Select(note => note.UnsavedCopy()).OfType<RecoveryCopy>().ToList();
        Stop();
        var writing = Task.Run(() => WriteFinalAsync(captured, copies));
        if (!writing.Wait(timeout))
        {
            logger.LogWarning("The session wasn't recorded in time as Windows ended the session.");
        }
    }

    public void Dispose()
    {
        Stop();
        windows.Added -= OnAdded;
        windows.Removed -= OnRemoved;
    }

    private async Task WriteFinalAsync(IReadOnlyList<(SavedWindow Session, SavedWindow? Project)> captured, IReadOnlyList<RecoveryCopy> copies)
    {
        try
        {
            foreach (var copy in copies)
            {
                await recovery.WriteAsync(copy);
            }

            await WriteAsync(captured);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            logger.LogError(exception, "Couldn't record the session as the app closed.");
        }
    }

    private async Task WriteAsync(IReadOnlyList<(SavedWindow Session, SavedWindow? Project)> captured)
    {
        await file.WriteAsync(new SavedSession(captured.Select(window => window.Session).ToList()));
        foreach (var (session, project) in captured)
        {
            if (session.Project is { } root && project is not null)
            {
                await ProjectFile(root).WriteAsync(project);
            }
        }
    }

    private ProjectStateFile ProjectFile(string root)
    {
        var key = Projects.ProjectPaths.Normalize(root);
        lock (projectFiles)
        {
            if (!projectFiles.TryGetValue(key, out var projectFile))
            {
                projectFile = ProjectStateFile.For(userDataFolder, key);
                projectFiles[key] = projectFile;
            }

            return projectFile;
        }
    }

    private void Stop()
    {
        isEnded = true;
        delay.Dispose();
        interval.Dispose();
    }

    private void OnAdded(Workspace workspace)
    {
        workspace.Changed += RequestSave;
        RequestSave();
    }

    // A window closed while others stay open is dropped from the session.
    private void OnRemoved(Workspace workspace)
    {
        workspace.Changed -= RequestSave;
        RequestSave();
    }
}
