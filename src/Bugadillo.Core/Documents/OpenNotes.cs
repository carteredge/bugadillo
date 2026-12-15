using Bugadillo.Core.Dialogs;
using Bugadillo.Core.Files;
using Bugadillo.Core.Hosting;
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
    TimeProvider clock,
    ILoggerFactory loggers)
{
    private readonly Dictionary<NoteDocument, int> holders = [];

    public IEnumerable<NoteDocument> All => holders.Keys;

    // A new, untitled note, held once.
    public NoteDocument CreateUntitled(DialogService dialogs, Func<Func<Task>, Task> dispatch) =>
        Hold(new NoteDocument(dialogs, fileDialogs, watcher, saving, userData, clock, loggers.CreateLogger<NoteDocument>(), dispatch));

    // The note at a path, held once more: the one already open, or a newly read one. Null if it couldn't be read.
    public async Task<NoteDocument?> OpenAsync(string path, DialogService dialogs, Func<Func<Task>, Task> dispatch)
    {
        if (Find(path) is { } open)
        {
            return Hold(open);
        }

        var note = new NoteDocument(dialogs, fileDialogs, watcher, saving, userData, clock, loggers.CreateLogger<NoteDocument>(), dispatch);
        if (await note.OpenAsync(path))
        {
            return Hold(note);
        }

        note.Dispose();
        return null;
    }

    public NoteDocument? Find(string path) =>
        holders.Keys.FirstOrDefault(note => note.NotePath is { } notePath && RecentItems.SamePath(notePath, path));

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
