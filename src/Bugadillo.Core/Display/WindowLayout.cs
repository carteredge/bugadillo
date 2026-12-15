namespace Bugadillo.Core.Display;

// Which optional parts of the window are shown. RememberedPreferences saves them in state.yaml.
public sealed class WindowLayout
{
    public event Action? Changed;

    public bool StatusBarVisible { get; private set; } = true;

    public void ToggleStatusBar() => SetStatusBarVisible(!StatusBarVisible);

    public void SetStatusBarVisible(bool visible)
    {
        if (StatusBarVisible == visible)
        {
            return;
        }

        StatusBarVisible = visible;
        Changed?.Invoke();
    }
}
