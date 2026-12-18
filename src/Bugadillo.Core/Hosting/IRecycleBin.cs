namespace Bugadillo.Core.Hosting;

// Windows' Recycle Bin, provided by the host app. Undo in the project explorer restores from it.
public interface IRecycleBin
{
    // Moves a file or folder to the Recycle Bin, and returns the key Restore takes to put that very item back (another
    // item recycled from the same path later has its own). Throws IOException if it couldn't be recycled.
    string Recycle(string path);

    // Puts the item back where it was. False if it's no longer in the Recycle Bin, or its place is taken.
    bool Restore(string key);
}
