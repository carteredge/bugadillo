using System.Text;
using Bugadillo.Core.Dialogs;
using Bugadillo.Core.Documents;
using Bugadillo.Core.Settings;
using Bugadillo.Core.Tabs;
using Microsoft.Extensions.Logging.Abstractions;

namespace Bugadillo.Tests.Fakes;

// A window's workspace with fake host services, temporary folders for notes and user data, and helpers for typing
// into a note and letting time pass. Dialogs are answered from Answers.
public sealed class WorkspaceHarness : IDisposable
{
    private readonly List<Task> dispatched = [];
    private readonly bool ownsFolders;

    private WorkspaceHarness(UserData userData, SavingSettings saving, TemporaryFolder notes, TemporaryFolder appData, OpenNotes? sharedNotes)
    {
        Notes = notes;
        AppData = appData;
        ownsFolders = sharedNotes is null;
        UserData = userData;
        Answers = new DialogAnswers(Dialogs);
        OpenNotes = sharedNotes ?? new OpenNotes(FileDialogs, Watcher, saving, userData, Clock, NullLoggerFactory.Instance);
        Workspace = new Workspace(Dialogs, FileDialogs, Window, Drops, OpenNotes, userData, saving, NullLogger<Workspace>.Instance)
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

    public ManualClock Clock { get; } = new();

    public UserData UserData { get; }

    public OpenNotes OpenNotes { get; }

    public Workspace Workspace { get; }

    public List<(Tab Tab, string Text)> Inserted { get; } = [];

    public NoteDocument Note => Workspace.ActiveNote!;

    public string RecoveryFolder => Path.Combine(AppData.Path, "recovery");

    public static async Task<WorkspaceHarness> CreateAsync(SavingSettings? saving = null, string? programSettings = null)
    {
        var notes = new TemporaryFolder();
        var appData = new TemporaryFolder();
        if (programSettings is not null)
        {
            await File.WriteAllTextAsync(Path.Combine(appData.Path, "settings.yaml"), programSettings);
        }

        return new WorkspaceHarness(await UserData.LoadAsync(appData.Path), saving ?? new SavingSettings(), notes, appData, sharedNotes: null);
    }

    // A second window: its own workspace and dialogs, sharing this one's notes and folders.
    public WorkspaceHarness OpenAnotherWindow() => new(UserData, new SavingSettings(), Notes, AppData, OpenNotes);

    public Task StartAsync() => Workspace.StartAsync(work =>
    {
        var task = work();
        dispatched.Add(task);
        return task;
    });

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
        if (ownsFolders)
        {
            Notes.Dispose();
            AppData.Dispose();
        }
    }
}
