using System.ComponentModel;
using System.Diagnostics;
using Bugadillo.Core.Hosting;
using Microsoft.Extensions.Logging;

namespace Bugadillo.App.Hosting;

// Hands the target to the Windows shell, as a double-click in Explorer would. LinkFollower decides what may be
// opened; this only opens it.
public sealed class ShellLauncher(ILogger<ShellLauncher> logger) : IShellLauncher
{
    public bool Open(string target)
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
            return true;
        }
        catch (Exception exception) when (exception is Win32Exception or InvalidOperationException or FileNotFoundException)
        {
            logger.LogError(exception, "Couldn't open {Target}.", target);
            return false;
        }
    }
}
