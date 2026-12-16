using Bugadillo.Core.Hosting;
using Bugadillo.Core.Markdown;
using Bugadillo.Core.Sessions;
using Bugadillo.Core.Tabs;
using Microsoft.Extensions.Logging;

namespace Bugadillo.App.Hosting;

// Creates the app's windows, each with its own host and file drops, and knows which one is active: a new window
// opens offset from it, and file dialogs belong to it. At launch it reopens the session's windows, and it says once
// when Windows is ending the user's session.
public sealed class AppWindows(EditorSettings settings, SessionRestore restore, ILogger<AppWindows> logger) : IWindowOpener
{
    private const string Title = "Bugadillo";

    private readonly List<MauiWindowHost> hosts = [];
    private MauiWindowHost? active;
    private bool sessionEnding;

    // Windows is shutting down, restarting, or signing out; raised once, on the UI thread, which the app may not
    // get back.
    public event Action? SessionEnding;

    public IntPtr ActiveHandle => (active ?? hosts.LastOrDefault())?.Handle ?? IntPtr.Zero;

    // The app's first window: the session's first window, with the rest opened after it, or a new window.
    public Window CreateFirst()
    {
        var reopened = restore.TakeWindows();
        foreach (var saved in reopened.Skip(1))
        {
            MainThread.BeginInvokeOnMainThread(() => Application.Current?.OpenWindow(Create(restored: saved)));
        }

        return Create(restored: reopened.FirstOrDefault());
    }

    public void OpenWindow(MovedTab? movedTab = null) => MainThread.BeginInvokeOnMainThread(() =>
    {
        var from = (active ?? hosts.LastOrDefault())?.Window;
        var window = Create(movedTab);
        if (from is not null)
        {
            window.X = from.X + settings.NewWindowOffsetPixels;
            window.Y = from.Y + settings.NewWindowOffsetPixels;
            window.Width = from.Width;
            window.Height = from.Height;
        }

        Application.Current?.OpenWindow(window);
    });

    private Window Create(MovedTab? movedTab = null, SavedWindow? restored = null)
    {
        var host = new MauiWindowHost();
        host.StartAt(restored?.Frame, restored?.DesktopId);
        var drops = new WebViewFileDrops();
        var page = new MainPage(new WindowStart(host, drops, movedTab, restored), drops);
        var window = new Window(page) { Title = Title };
        host.Attach(window);
        hosts.Add(host);
        host.Activated += () => active = host;
        host.SessionEnding += OnSessionEnding;
        window.Created += (_, _) => LogLifecycle("Window opened");
        window.Destroying += (_, _) =>
        {
            LogLifecycle("Window closed");
            hosts.Remove(host);
            if (active == host)
            {
                active = null;
            }

            // Ends the web view's services, such as its Workspace, which lets go of its notes.
            page.Disconnect();
        };
        return window;
    }

    // Every window hears it; it's passed on once.
    private void OnSessionEnding()
    {
        if (sessionEnding)
        {
            return;
        }

        sessionEnding = true;
        LogLifecycle("Windows is ending the session");
        SessionEnding?.Invoke();
    }

    private void LogLifecycle(string lifecycleEvent) =>
        logger.LogInformation("{LifecycleEvent} (process {ProcessId})", lifecycleEvent, Environment.ProcessId);
}
