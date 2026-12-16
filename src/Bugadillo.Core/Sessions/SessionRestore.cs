using Bugadillo.Core.Files;
using Bugadillo.Core.Settings;

namespace Bugadillo.Core.Sessions;

// The session reopened at launch. The host takes its windows once and opens one window for each; each window's
// workspace then rebuilds its tabs. They take turns, since a note can be shared by several windows and must be
// opened once. The first window waits until every window is done, then lists the files that couldn't be reopened
// and any recovery copies left over.
public sealed class SessionRestore
{
    private readonly SavedSession? saved;
    private readonly SemaphoreSlim turn = new(1, 1);
    private readonly TaskCompletionSource allDone = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly List<string> missing = [];
    private IReadOnlyList<SavedWindow>? taken;
    private int remaining;

    public SessionRestore(SavedSession? saved, bool reopenFiles)
    {
        this.saved = reopenFiles ? saved : null;
    }

    // Whether "Reopen files on start" is on: settings.yaml, otherwise the environment's default.
    public static bool ReopenFiles(UserData userData, SessionSettings settings) =>
        UserData.ReadBool(userData.Settings, SessionSettings.ReopenFilesKey) ?? settings.ReopenFiles;

    // The windows to reopen, first window first. Empty after the first call, when the setting is off, or when there's
    // no saved session.
    public IReadOnlyList<SavedWindow> TakeWindows()
    {
        if (taken is not null)
        {
            return [];
        }

        taken = saved?.Windows ?? [];
        remaining = taken.Count;
        if (remaining == 0)
        {
            allDone.TrySetResult();
        }

        return taken;
    }

    public bool IsFirst(SavedWindow window) => taken is { Count: > 0 } && ReferenceEquals(taken[0], window);

    // Loads the recovery copies once, for every window, before any window takes copies for its tabs.
    public Task<bool>? RecoveryLoad { get; set; }

    public IReadOnlyList<string> Missing => missing;

    public Task AllWindowsDone => allDone.Task;

    public Task WaitTurnAsync() => turn.WaitAsync();

    public void EndTurn() => turn.Release();

    public void AddMissing(string path)
    {
        if (!missing.Any(listed => RecentItems.SamePath(listed, path)))
        {
            missing.Add(path);
        }
    }

    public void WindowDone()
    {
        if (--remaining <= 0)
        {
            allDone.TrySetResult();
        }
    }
}
