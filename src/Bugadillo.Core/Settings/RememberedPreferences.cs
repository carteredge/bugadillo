using Bugadillo.Core.Display;

namespace Bugadillo.Core.Settings;

// Restores zoom and Word Wrap (program settings, settings.yaml) and the status bar (window layout, state.yaml) at
// startup, and saves them whenever they change.
public sealed class RememberedPreferences : IDisposable
{
    private readonly UserData userData;
    private readonly DocumentZoom zoom;
    private readonly WindowLayout layout;
    private readonly Func<YamlSettingsFile, Task<bool>> save;

    public RememberedPreferences(UserData userData, DocumentZoom zoom, WindowLayout layout, Func<YamlSettingsFile, Task<bool>> save)
    {
        this.userData = userData;
        this.zoom = zoom;
        this.layout = layout;
        this.save = save;
        zoom.SetPercent(UserData.ReadNumber(userData.Settings, UserData.ZoomKey) ?? DocumentZoom.DefaultPercent);
        layout.SetStatusBarVisible(UserData.ReadBool(userData.State, UserData.StatusBarKey) ?? true);
        zoom.Changed += OnZoomChanged;
        layout.Changed += OnLayoutChanged;
    }

    public bool WordWrap => UserData.ReadBool(userData.Settings, UserData.WordWrapKey) ?? true;

    public Task SaveWordWrapAsync(bool wordWrap)
    {
        if (wordWrap == WordWrap)
        {
            return Task.CompletedTask;
        }

        UserData.WriteBool(userData.Settings, UserData.WordWrapKey, wordWrap);
        return save(userData.Settings);
    }

    public void Dispose()
    {
        zoom.Changed -= OnZoomChanged;
        layout.Changed -= OnLayoutChanged;
    }

    private void OnZoomChanged()
    {
        UserData.WriteNumber(userData.Settings, UserData.ZoomKey, zoom.Percent);
        _ = save(userData.Settings);
    }

    private void OnLayoutChanged()
    {
        UserData.WriteBool(userData.State, UserData.StatusBarKey, layout.StatusBarVisible);
        _ = save(userData.State);
    }
}
