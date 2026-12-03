using Bugadillo.Core.Display;

namespace Bugadillo.Core.Keyboard;

public sealed class ApplicationCommands(DocumentZoom zoom)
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
            default:
                return false;
        }
    }
}
