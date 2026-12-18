using Bugadillo.Core.Display;
using Bugadillo.Core.Hosting;

namespace Bugadillo.Core.Keyboard;

// Commands that act on the window rather than on a document.
public sealed class ApplicationCommands(DocumentZoom zoom, WindowLayout layout, IApplicationLifetime lifetime)
{
    public bool Run(string command)
    {
        switch (command)
        {
            case Commands.ZoomIn:
                zoom.ZoomIn();
                return true;
            case Commands.ZoomOut:
                zoom.ZoomOut();
                return true;
            case Commands.ZoomReset:
                zoom.Reset();
                return true;
            case Commands.ToggleStatusBar:
                layout.ToggleStatusBar();
                return true;
            case Commands.ToggleExplorer:
                layout.ToggleExplorer();
                return true;
            case Commands.ToggleShowAllFiles:
                layout.ToggleShowAllFiles();
                return true;
            case Commands.Exit:
                lifetime.Exit();
                return true;
            default:
                return false;
        }
    }
}
