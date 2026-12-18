namespace Bugadillo.Core.Display;

// Which optional parts of the window are shown, and how wide the project explorer is. RememberedPreferences saves
// them in state.yaml.
public sealed class WindowLayout
{
    public event Action? Changed;

    public bool StatusBarVisible { get; private set; } = true;

    public bool ExplorerVisible { get; private set; } = true;

    // In CSS pixels. Zero until set, meaning the environment's default width.
    public int ExplorerWidth { get; private set; }

    // The explorer lists YAML files, names starting with a dot, and tags/ too.
    public bool ShowAllFiles { get; private set; }

    public void ToggleStatusBar() => SetStatusBarVisible(!StatusBarVisible);

    public void SetStatusBarVisible(bool visible) => Set(StatusBarVisible, visible, () => StatusBarVisible = visible);

    public void ToggleExplorer() => SetExplorerVisible(!ExplorerVisible);

    public void SetExplorerVisible(bool visible) => Set(ExplorerVisible, visible, () => ExplorerVisible = visible);

    public void SetExplorerWidth(int width) => Set(ExplorerWidth, Math.Max(width, 0), () => ExplorerWidth = Math.Max(width, 0));

    public void ToggleShowAllFiles() => SetShowAllFiles(!ShowAllFiles);

    public void SetShowAllFiles(bool showAll) => Set(ShowAllFiles, showAll, () => ShowAllFiles = showAll);

    private void Set<T>(T current, T value, Action apply)
    {
        if (EqualityComparer<T>.Default.Equals(current, value))
        {
            return;
        }

        apply();
        Changed?.Invoke();
    }
}
