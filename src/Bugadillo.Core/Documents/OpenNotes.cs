using Bugadillo.Core.Dialogs;
using Bugadillo.Core.Files;
using Bugadillo.Core.Hosting;
using Bugadillo.Core.Projects;
using Bugadillo.Core.Settings;
using Microsoft.Extensions.Logging;

namespace Bugadillo.Core.Documents;

// Every note open in any tab of any window, so a note opened twice is one shared document. Tabs hold a note
// with Hold and let it go with Release; the note closes when the last tab lets go.
public sealed class OpenNotes(
    ISystemFileDialogs fileDialogs,
    IFileWatcher watcher,
    SavingSettings saving,
    UserData userData,
    OpenProjects projects,
    TimeProvider clock,
    ILoggerFactory loggers)
{
    private readonly Dictionary<NoteDocument, int> holders = [];

    // The recovery copies listed in the recovery tab, which every note checks before saving.
    public RecoveryList Recovery { get; } = new(new RecoveryStore(userData.RecoveryFolder));

    public IEnumerable<NoteDocument> All => holders.Keys;

    // A new, untitled note, held once.
    public NoteDocument CreateUntitled(DialogService dialogs, Func<Func<Task>, Task> dispatch) => Hold(Create(dialogs, dispatch));

    // The note at a path, held once more: the one already open, or a newly read one. Null if it couldn't be read.
    public async Task<NoteDocument?> OpenAsync(string path, DialogService dialogs, Func<Func<Task>, Task> dispatch, bool rememberRecent = true)
    {
        if (Find(path) is { } open)
        {
            return Hold(open);
        }

        var note = Create(dialogs, dispatch);
        if (await note.OpenAsync(path, rememberRecent))
        {
            return Hold(note);
        }

        note.Dispose();
        return null;
    }

    // Project Settings' own documents stand for project files without being them, so they're never found as notes.
    public NoteDocument? Find(string path) =>
        holders.Keys.FirstOrDefault(note => !note.IsProjectSettings && note.NotePath is { } notePath && RecentItems.SamePath(notePath, path));

    private NoteDocument Create(DialogService dialogs, Func<Func<Task>, Task> dispatch)
    {
        var note = new NoteDocument(dialogs, fileDialogs, watcher, saving, userData, Recovery, projects, clock, loggers.CreateLogger<NoteDocument>(), dispatch);
        note.AfterSaveAsync = () => RefreshAfterSavingAsync(note);
        return note;
    }

    // A project's file edited as plain text and saved changes the project's settings, as the Project Settings page
    // does: every open note of the project reads them again.
    private async Task RefreshAfterSavingAsync(NoteDocument saved)
    {
        if (saved.NotePath is not { } path || saved.ProjectRoot is not { } root || !ProjectPaths.Same(path, ProjectFile.In(root)))
        {
            return;
        }

        foreach (var note in holders.Keys.Where(note => note != saved && note.SharesProjectWith(saved)).ToList())
        {
            await note.RefreshProjectAsync();
        }
    }

    // A project opened or closed in some window, which may change the project of any open note.
    public async Task RefreshProjectsAsync()
    {
        foreach (var note in holders.Keys.ToList())
        {
            await note.RefreshProjectAsync();
        }
    }

    // Files or folders were renamed or moved in the explorer: every open note in them follows, even when only the
    // case of a name changed.
    public async Task MoveAsync(IReadOnlyList<PathMove> moves)
    {
        foreach (var note in holders.Keys.ToList())
        {
            if (note.NotePath is { } path && LinkRewriter.Moved(path, moves) is var moved && moved != path)
            {
                await note.MoveToAsync(moved);
            }
        }
    }

    // The explorer removed these files or folders: the open notes in them are crossed out, without a message.
    public async Task MarkMissingAsync(IEnumerable<string> paths)
    {
        var removed = paths.ToList();
        foreach (var note in holders.Keys.ToList())
        {
            if (note.NotePath is { } path && removed.Any(gone => RecentItems.SamePath(path, gone) || ProjectPaths.IsWithin(path, gone)))
            {
                await note.MarkMissingAsync();
            }
        }
    }

    public NoteDocument? FindByRecoveryId(string id) => holders.Keys.FirstOrDefault(note => note.RecoveryId == id);

    public NoteDocument Hold(NoteDocument note)
    {
        holders[note] = holders.GetValueOrDefault(note) + 1;
        return note;
    }

    public int HolderCount(NoteDocument note) => holders.GetValueOrDefault(note);

    public void Release(NoteDocument note)
    {
        if (!holders.TryGetValue(note, out var count))
        {
            return;
        }

        if (count > 1)
        {
            holders[note] = count - 1;
            return;
        }

        holders.Remove(note);
        note.Dispose();
    }
}
