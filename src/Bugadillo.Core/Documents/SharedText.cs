using System.Text.Json;

namespace Bugadillo.Core.Documents;

// One update an editor made, in CodeMirror's format, with the ID of the editor that made it.
public sealed record TextUpdate(string ClientId, JsonElement Changes);

// The central copy of a note's text, which every editor showing the note keeps in step with: the authority in
// @codemirror/collab's protocol. An editor pushes its updates with the version it last saw; they're accepted only
// if no one else's came first, otherwise the editor pulls the missing ones, fits its own after them, and tries
// again. The version is the number of updates accepted.
//
// It's also the note's text for file handling: saving reads it, and loading a file replaces it,
// which reaches every editor as an update. Unsaved changes are worked out here, against the text last saved.
public sealed class SharedText(string text)
{
    public const string HostClientId = "host";

    private readonly List<TextUpdate> updates = [];
    private string? savedText = text;

    public string Text { get; private set; } = text;

    public int Version => updates.Count;

    public bool IsDirty => Text != savedText;

    // The text last saved, or null when nothing on disk matches the text.
    public string? SavedText => savedText;

    // New updates were accepted; editors that haven't seen them should pull.
    public event Action? Updated;

    // An editor changed the text; the argument says whether it now differs from the text last saved.
    public event Action<bool>? Edited;

    public bool Push(int version, IReadOnlyList<TextUpdate> incoming)
    {
        if (version != Version)
        {
            return false;
        }

        if (incoming.Count == 0)
        {
            return true;
        }

        foreach (var update in incoming)
        {
            Text = ChangeSetJson.Apply(Text, update.Changes);
            updates.Add(update);
        }

        Updated?.Invoke();
        Edited?.Invoke(IsDirty);
        return true;
    }

    public IReadOnlyList<TextUpdate> Pull(int version) => updates.Skip(version).ToList();

    // Replaces the text, as an update every editor receives; the new text counts as saved.
    public void Load(string newText)
    {
        savedText = newText;
        if (newText == Text)
        {
            return;
        }

        updates.Add(new TextUpdate(HostClientId, ChangeSetJson.ReplaceAll(Text.Length, newText)));
        Text = newText;
        Updated?.Invoke();
    }

    // Edits made by the app rather than an editor, such as updating links: every editor receives them, and they count
    // as unsaved changes. The edits are in order and don't overlap.
    public void Edit(IReadOnlyList<Markdown.TextEdit> edits)
    {
        if (edits.Count == 0)
        {
            return;
        }

        var changes = ChangeSetJson.Edit(Text.Length, edits);
        Text = ChangeSetJson.Apply(Text, changes);
        updates.Add(new TextUpdate(HostClientId, changes));
        Updated?.Invoke();
        Edited?.Invoke(IsDirty);
    }

    // The text that is now on disk, so the text has unsaved changes exactly when it differs from it.
    public void MarkSaved(string newText) => savedText = newText;

    // Nothing on disk matches the text any more, so it has unsaved changes until the next save.
    public void MarkUnsaved() => savedText = null;
}