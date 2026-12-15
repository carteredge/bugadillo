namespace Bugadillo.Core.Files;

public interface IFileWatcher
{
    // Changed runs when the file's content may have changed; Gone when it's deleted or renamed away. Both run on
    // a background thread.
    IDisposable Watch(string path, Action changed, Action gone);
}

public sealed class FileWatcher : IFileWatcher
{
    public IDisposable Watch(string path, Action changed, Action gone)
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
            else
            {
                gone();
            }
        };
        watcher.EnableRaisingEvents = true;
        return watcher;
    }
}
