namespace Bugadillo.Core.Hosting;

// Opens a web address, file, or folder as Windows would on a double-click. False means Windows couldn't open it.
public interface IShellLauncher
{
    bool Open(string target);
}
