using System.Text;
using Bugadillo.Core.Dialogs;
using Bugadillo.Core.Display;
using Bugadillo.Core.Documents;
using Bugadillo.Core.Projects;
using Bugadillo.Core.Sessions;
using Bugadillo.Core.Settings;
using Bugadillo.Core.Tabs;
using Microsoft.Extensions.Logging.Abstractions;

namespace Bugadillo.Tests.Fakes;

// A window's workspace with fake host services, temporary folders for notes and user data, and helpers for typing
// into a note and letting time pass. Dialogs are answered from Answers. Windows opened from one harness share its
// notes, folders, and session. Unless created without one, the notes folder counts as an open project (without being
// open in the explorer), as most tests of project settings expect.
public sealed class WorkspaceHarness : IDisposable
{
    private readonly List<Task> dispatched = [];
    private readonly bool ownsFolders;

    private WorkspaceHarness(
        UserData userData, SavingSettings saving, TemporaryFolder notes, TemporaryFolder appData, WorkspaceHarness? first, SavedSession? session)
    {
        Notes = notes;
        AppData = appData;
        ownsFolders = first is null;
        UserData = userData;
        Answers = new DialogAnswers(Dialogs);
        Projects = first?.Projects ?? new OpenProjects();
        OpenNotes = first?.OpenNotes ?? new OpenNotes(FileDialogs, Watcher, saving, userData, Projects, Clock, NullLoggerFactory.Instance);
        OpenWindows = first?.OpenWindows ?? new OpenWindows();
        SessionFile = first?.SessionFile ?? SessionFile.In(appData.Path);
        Restore = first?.Restore ?? new SessionRestore(session, reopenFiles: true);
        Recorder = first?.Recorder ?? new SessionRecorder(
            OpenWindows, OpenNotes, SessionFile, Restore, userData, new SessionSettings(), Clock, NullLogger<SessionRecorder>.Instance);
        Explorer = new ExplorerTree(FolderWatcher, Layout);
        Histories = first?.Histories ?? new ProjectHistories();
        RecycleBin = first?.RecycleBin ?? new FakeRecycleBin(Path.Combine(appData.Path, "bin"));
        Clipboard = first?.Clipboard ?? new FakeFileClipboard();
        Operations = new ExplorerOperations(Dialogs, OpenNotes, Explorer, Histories, RecycleBin, Clipboard, userData, NullLogger<ExplorerOperations>.Instance);
        Workspace = new Workspace(
            Dialogs, FileDialogs, Window, Drops, OpenNotes, OpenWindows, Opener, userData, saving, Restore, Recorder, Explorer, Projects, Shell,
            NullLogger<Workspace>.Instance)
        {
            InsertAtDrop = (tab, text) =>
            {
                Inserted.Add((tab, text));
                return Task.CompletedTask;
            },
        };
    }

    public TemporaryFolder Notes { get; }

    public TemporaryFolder AppData { get; }

    public DialogService Dialogs { get; } = new();

    public DialogAnswers Answers { get; }

    public FakeSystemFileDialogs FileDialogs { get; } = new();

    public FakeWindowHost Window { get; } = new();

    public FakeFileWatcher Watcher { get; } = new();

    public FakeFileDrops Drops { get; } = new();

    public FakeFolderWatcher FolderWatcher { get; } = new();

    public FakeShellLauncher Shell { get; } = new();

    public WindowLayout Layout { get; } = new();

    public ExplorerTree Explorer { get; }

    public ProjectHistories Histories { get; }

    public FakeRecycleBin RecycleBin { get; }

    public FakeFileClipboard Clipboard { get; }

    public ExplorerOperations Operations { get; }

    public OpenProjects Projects { get; }

    public FakeWindowOpener Opener { get; } = new();

    public OpenWindows OpenWindows { get; }

    public ManualClock Clock { get; } = new();

    public UserData UserData { get; }

    public OpenNotes OpenNotes { get; }

    public SessionFile SessionFile { get; }

    public SessionRestore Restore { get; }

    public SessionRecorder Recorder { get; }

    public Workspace Workspace { get; }

    public List<(Tab Tab, string Text)> Inserted { get; } = [];

    public NoteDocument Note => Workspace.ActiveNote!;

    public string RecoveryFolder => Path.Combine(AppData.Path, "recovery");

    public static async Task<WorkspaceHarness> CreateAsync(
        SavingSettings? saving = null, string? programSettings = null, SavedSession? session = null, bool notesFolderIsProject = true)
    {
        var notes = new TemporaryFolder();
        var appData = new TemporaryFolder();
        if (programSettings is not null)
        {
            await File.WriteAllTextAsync(Path.Combine(appData.Path, "settings.yaml"), programSettings);
        }

        var harness = new WorkspaceHarness(await UserData.LoadAsync(appData.Path), saving ?? new SavingSettings(), notes, appData, first: null, session);
        if (notesFolderIsProject)
        {
            harness.Projects.Add(notes.Path);
        }

        return harness;
    }

    // A second window: its own workspace and dialogs, sharing this one's notes, windows, folders, and session.
    public WorkspaceHarness OpenAnotherWindow() => new(UserData, new SavingSettings(), Notes, AppData, this, session: null);

    public Task StartAsync(MovedTab? movedTab = null, SavedWindow? restored = null) => Workspace.StartAsync(work =>
    {
        var task = work();
        dispatched.Add(task);
        return task;
    }, movedTab, restored);

    public async Task<string> WriteNoteAsync(string name, string text)
    {
        var path = Notes.File(name);
        await File.WriteAllTextAsync(path, text, new UTF8Encoding(false));
        return path;
    }

    // Opens a note through File > Open File and returns it.
    public async Task<NoteDocument> OpenAsync(string path)
    {
        FileDialogs.OpenAnswers.Enqueue(path);
        await Workspace.OpenFileAsync();
        return Note;
    }

    // Replaces a note's text as an editor would, through its shared text.
    public static void Type(NoteDocument note, string text) =>
        Assert.True(note.Text.Push(note.Text.Version, [new TextUpdate("test", ChangeSetJson.ReplaceAll(note.Text.Text.Length, text))]));

    public async Task PauseAsync(NoteDocument note)
    {
        Clock.Advance(TimeSpan.FromSeconds(2));
        await note.RunDueWorkAsync();
    }

    // Waits for work started by the watcher, focus loss, or drops.
    public async Task SettleAsync()
    {
        while (dispatched.Count > 0)
        {
            var tasks = dispatched.ToList();
            dispatched.Clear();
            await Task.WhenAll(tasks);
        }
    }

    public void Dispose()
    {
        Workspace.Dispose();
        Explorer.Dispose();
        if (ownsFolders)
        {
            Recorder.Dispose();
            Notes.Dispose();
            AppData.Dispose();
        }
    }
}
