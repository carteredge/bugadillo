namespace Bugadillo.Core.Files;

// The recovery copies found when the app started, listed in the recovery tab until each is restored, discarded, or
// kept for the next start. Notes check it before saving, so a save doesn't silently leave a listed copy's changes
// behind.
public sealed class RecoveryList(RecoveryStore store)
{
    private readonly List<RecoveryCopy> copies = [];

    // Newest first.
    public IReadOnlyList<RecoveryCopy> Copies => copies;

    public async Task LoadAsync()
    {
        copies.Clear();
        copies.AddRange(await store.AllAsync());
    }

    public bool Contains(RecoveryCopy copy) => copies.Contains(copy);

    // A listed copy of the note at this path holds text other than this.
    public bool HasOtherChanges(string notePath, string text) =>
        copies.Any(copy => copy.Key.NotePath is { } copyPath && RecentItems.SamePath(copyPath, notePath) && copy.Text != text);

    // Restored: the note it was restored into owns the copy now.
    public void Take(RecoveryCopy copy) => copies.Remove(copy);

    public void Discard(RecoveryCopy copy)
    {
        store.Delete(copy.Key);
        copies.Remove(copy);
    }

    // Copies kept only to bring back a crossed-out tab hold no unsaved work, so once no tab has claimed them they go.
    public void DiscardUnedited()
    {
        foreach (var copy in copies.Where(copy => copy.IsUnedited).ToList())
        {
            Discard(copy);
        }
    }

    // The copies stay on disk, to be listed again at the next start.
    public void Keep() => copies.Clear();
}
