namespace Bugadillo.Core.Display;

// Which optional parts of the window are shown. Not saved yet; that comes with program settings.
public sealed class WindowLayout
{
    public event Action? Changed;

    public bool StatusBarVisible { get; private set; } = true;

    public void ToggleStatusBar()
    {
        StatusBarVisible = !StatusBarVisible;
        Changed?.Invoke();
    }
}
