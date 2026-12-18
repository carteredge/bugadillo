namespace Bugadillo.Core.Hosting;

// The window services of one web view, as the window's scoped IWindowHost and IFileDrops. Services are created per
// web view before the web view's root component learns which native window it's in, so they're given this
// connection, and the root component connects it to the window's own host and drops once it knows them.
public sealed class WindowConnection : IWindowHost, IFileDrops
{
    private IWindowHost? host;
    private string? title;

    public event Action? Activated;

    public event Action? Deactivated;

    public event Action? Closed;

    public event Action<IReadOnlyList<string>>? Dropped;

    public event Action<IReadOnlyList<string>, string>? DroppedOnExplorer;

    public Func<Task<bool>>? ConfirmClose { get; set; }

    public WindowFrame? Frame => host?.Frame;

    public string? DesktopId => host?.DesktopId;

    // Once only; a title set before connecting is passed on.
    public void Connect(WindowStart start)
    {
        if (host is not null)
        {
            return;
        }

        host = start.Host;
        host.Activated += () => Activated?.Invoke();
        host.Deactivated += () => Deactivated?.Invoke();
        host.Closed += () => Closed?.Invoke();
        host.ConfirmClose = () => ConfirmClose?.Invoke() ?? Task.FromResult(true);
        start.Drops.Dropped += paths => Dropped?.Invoke(paths);
        start.Drops.DroppedOnExplorer += (paths, folder) => DroppedOnExplorer?.Invoke(paths, folder);
        if (title is not null)
        {
            host.SetTitle(title);
        }
    }

    public void BringToFront() => host?.BringToFront();

    public void SetTitle(string newTitle)
    {
        title = newTitle;
        host?.SetTitle(newTitle);
    }
}
