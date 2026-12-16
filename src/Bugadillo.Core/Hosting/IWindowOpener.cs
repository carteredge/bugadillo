using Bugadillo.Core.Tabs;

namespace Bugadillo.Core.Hosting;

// Opens another of the app's windows, near the active one. With a moved tab, the new window starts with that tab
// instead of a new-tab page.
public interface IWindowOpener
{
    void OpenWindow(MovedTab? movedTab = null);
}
