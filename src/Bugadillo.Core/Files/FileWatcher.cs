namespace Bugadillo.Core.Files;

public interface IFileWatcher
{
    // Changed runs when the file's content may have changed; Gone when it's deleted or moved away; Renamed, with the
    // new path, when it's renamed in its folder (a move to another folder looks like a delete). All run on a
    // background thread.
    IDisposable Watch(string path, Action changed, Action gone, Action<string> renamed);
}

public sealed class FileWatcher : IFileWatcher
{
    public IDisposable Watch(string path, Action changed, Action gone, Action<string> renamed)
    {
        var fullPath = Path.GetFullPath(path);
        var watcher = new FileSystemWatcher(Path.GetDirectoryName(fullPath)!, Path.GetFileName(fullPath))
        {
            NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.FileName,
        };
        watcher.Changed += (_, _) => changed();
        watcher.Created += (_, _) => changed();
        watcher.Deleted += (_, _) => gone();
        watcher.Renamed += (_, args) =>
        {
            if (RecentItems.SamePath(args.FullPath, fullPath))
            {
                changed();
            }
            else if (RecentItems.SamePath(args.OldFullPath, fullPath))
            {
                renamed(args.FullPath);
            }
            else
            {
                gone();
            }
        };
        watcher.EnableRaisingEvents = true;
        return watcher;
    }
}
