namespace Bugadillo.Core.Files;

public interface IFolderWatcher
{
    // Changed runs with the folder whose entries may have changed (a file or folder added, removed, or renamed in
    // it), or with the watched folder itself when changes were missed. It runs on a background thread.
    IDisposable Watch(string folder, Action<string> changed);
}

// Watches a folder and everything in it, for the project explorer.
public sealed class FolderWatcher : IFolderWatcher
{
    public IDisposable Watch(string folder, Action<string> changed)
    {
        var root = Path.GetFullPath(folder);
        var watcher = new FileSystemWatcher(root)
        {
            IncludeSubdirectories = true,
            NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName,
        };
        void ParentChanged(string path) => changed(Path.GetDirectoryName(path) ?? root);
        watcher.Created += (_, args) => ParentChanged(args.FullPath);
        watcher.Deleted += (_, args) => ParentChanged(args.FullPath);
        watcher.Renamed += (_, args) =>
        {
            ParentChanged(args.OldFullPath);
            ParentChanged(args.FullPath);
        };

        // The watcher's buffer overflowed, so some changes weren't reported: everything is read again.
        watcher.Error += (_, _) => changed(root);
        watcher.EnableRaisingEvents = true;
        return watcher;
    }
}
