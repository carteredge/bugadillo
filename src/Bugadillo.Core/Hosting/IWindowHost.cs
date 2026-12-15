namespace Bugadillo.Core.Hosting;

// The native window around the web view.
public interface IWindowHost
{
    // When the window loses focus to another program.
    event Action? Deactivated;

    // Asked when the user closes the window; closing goes ahead only if it answers true.
    Func<Task<bool>>? ConfirmClose { get; set; }

    void SetTitle(string title);
}
