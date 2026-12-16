namespace Bugadillo.Core.Tabs;

// Every window's workspace, so Exit can ask about every window's unsaved notes at once, a note shared between
// windows can move to another window when the one it last used closes, and the session can record every window.
public sealed class OpenWindows
{
    private readonly List<Workspace> workspaces = [];
    private bool hasHadWindow;

    public IReadOnlyList<Workspace> All => workspaces;

    public event Action<Workspace>? Added;

    public event Action<Workspace>? Removed;

    public IEnumerable<Tab> AllTabs => workspaces.SelectMany(workspace => workspace.AllTabs);

    // True for the first window of the app's run, the one that offers recovery copies.
    public bool Add(Workspace workspace)
    {
        var isFirst = !hasHadWindow;
        hasHadWindow = true;
        if (!workspaces.Contains(workspace))
        {
            workspaces.Add(workspace);
            Added?.Invoke(workspace);
        }

        return isFirst;
    }

    public void Remove(Workspace workspace)
    {
        if (workspaces.Remove(workspace))
        {
            Removed?.Invoke(workspace);
        }
    }
}
