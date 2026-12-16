using Bugadillo.Core.Sessions;
using Bugadillo.Core.Tabs;

namespace Bugadillo.Core.Hosting;

// What the host gives a new window's root component: the native window's services, and the tab it was opened
// with by Move to New Window, or the window it reopens from the session, if any.
public sealed record WindowStart(IWindowHost Host, IFileDrops Drops, MovedTab? MovedTab = null, SavedWindow? Restored = null);
