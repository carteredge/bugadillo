namespace Bugadillo.Core.Hosting;

// The native window around the web view.
public interface IWindowHost
{
    // When the window gets focus, from another program or another of the app's windows.
    event Action? Activated;

    // When the window loses focus, to another program or another of the app's windows.
    event Action? Deactivated;

    // When the window has closed, after any ConfirmClose said yes.
    event Action? Closed;

    // Asked when the user closes the window; closing goes ahead only if it answers true.
    Func<Task<bool>>? ConfirmClose { get; set; }

    // Where the window is now, for the session. Null before the native window exists.
    WindowFrame? Frame { get; }

    // The virtual desktop the window is on, for the session. Null if it can't be told.
    string? DesktopId { get; }

    void SetTitle(string title);

    // Brings the window in front of the others and gives it focus, as when its folder is opened from another window.
    void BringToFront();
}
