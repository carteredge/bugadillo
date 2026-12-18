using Bugadillo.Core.Files;
using Bugadillo.Core.Hosting;
using Bugadillo.Core.Tabs;

namespace Bugadillo.Tests.Fakes;

// Stand-ins for the host's file dialogs, window, file and folder watchers, and drops. Shared with the UI tests,
// which link this file.
public sealed class FakeSystemFileDialogs : ISystemFileDialogs
{
    public Queue<string?> OpenAnswers { get; } = new();

    public Queue<string?> SaveAnswers { get; } = new();

    public Queue<string?> FolderAnswers { get; } = new();

    public List<(string SuggestedName, string? StartFolder)> SaveRequests { get; } = [];

    public Task<string?> PickFileToOpenAsync() => Task.FromResult(OpenAnswers.Count > 0 ? OpenAnswers.Dequeue() : null);

    public Task<string?> PickFileToSaveAsync(string suggestedName, string? startFolder)
    {
        SaveRequests.Add((suggestedName, startFolder));
        return Task.FromResult(SaveAnswers.Count > 0 ? SaveAnswers.Dequeue() : null);
    }

    public Task<string?> PickFolderToOpenAsync() => Task.FromResult(FolderAnswers.Count > 0 ? FolderAnswers.Dequeue() : null);
}

public sealed class FakeWindowHost : IWindowHost
{
    public event Action? Activated;

    public event Action? Deactivated;

    public event Action? Closed;

    public Func<Task<bool>>? ConfirmClose { get; set; }

    public WindowFrame? Frame { get; set; }

    public string? DesktopId { get; set; }

    public string Title { get; private set; } = "";

    public int BroughtToFront { get; private set; }

    public void SetTitle(string title) => Title = title;

    public void BringToFront() => BroughtToFront++;

    public void Deactivate() => Deactivated?.Invoke();

    public void Activate() => Activated?.Invoke();

    public void Close() => Closed?.Invoke();
}

// Records the windows asked for instead of opening them.
public sealed class FakeWindowOpener : IWindowOpener
{
    public List<MovedTab?> Opened { get; } = [];

    public void OpenWindow(MovedTab? movedTab = null) => Opened.Add(movedTab);
}

// Remembers the watched folder; Change reports a change in one of its folders, as the real watcher would.
public sealed class FakeFolderWatcher : IFolderWatcher
{
    public string? WatchedFolder { get; private set; }

    private Action<string>? changed;

    public IDisposable Watch(string folder, Action<string> onChanged)
    {
        WatchedFolder = folder;
        changed = onChanged;
        return new Unwatch(this);
    }

    public void Change(string folder) => changed?.Invoke(folder);

    private sealed class Unwatch(FakeFolderWatcher watcher) : IDisposable
    {
        public void Dispose()
        {
            watcher.WatchedFolder = null;
            watcher.changed = null;
        }
    }
}

public sealed class FakeFileWatcher : IFileWatcher
{
    public string? WatchedPath { get; private set; }

    public Action? Changed { get; private set; }

    public Action? Gone { get; private set; }

    public Action<string>? Renamed { get; private set; }

    public IDisposable Watch(string path, Action changed, Action gone, Action<string> renamed)
    {
        WatchedPath = path;
        Changed = changed;
        Gone = gone;
        Renamed = renamed;
        return new Unwatch(this);
    }

    private sealed class Unwatch(FakeFileWatcher watcher) : IDisposable
    {
        public void Dispose() => watcher.WatchedPath = null;
    }
}

// Recycled items are moved to a folder of their own, and put back from it. The key is where each one went.
public sealed class FakeRecycleBin(string folder) : IRecycleBin
{
    private readonly List<(string Original, string Recycled)> items = [];

    // Everything ever recycled, in order.
    public List<string> Recycled { get; } = [];

    public bool Fails { get; set; }

    public string Recycle(string path)
    {
        if (Fails || !(File.Exists(path) || Directory.Exists(path)))
        {
            throw new IOException($"Couldn't recycle {path}.");
        }

        Directory.CreateDirectory(folder);
        var recycled = Path.Combine(folder, Guid.NewGuid().ToString("N"));
        if (Directory.Exists(path))
        {
            Directory.Move(path, recycled);
        }
        else
        {
            File.Move(path, recycled);
        }

        items.Add((path, recycled));
        Recycled.Add(path);
        return recycled;
    }

    public bool Restore(string key)
    {
        var index = items.FindIndex(item => item.Recycled == key);
        var path = index < 0 ? null : items[index].Original;
        if (path is null || File.Exists(path) || Directory.Exists(path))
        {
            return false;
        }

        var recycled = key;
        if (Directory.Exists(recycled))
        {
            Directory.Move(recycled, path);
        }
        else
        {
            File.Move(recycled, path);
        }

        items.RemoveAt(index);
        return true;
    }

    public void Empty() => items.Clear();
}

public sealed class FakeFileClipboard : IFileClipboard
{
    public ClipboardFiles? Content { get; set; }

    public Task SetAsync(IReadOnlyList<string> paths, bool isCut)
    {
        Content = new ClipboardFiles(paths, isCut);
        return Task.CompletedTask;
    }

    public Task<ClipboardFiles?> GetAsync() => Task.FromResult(Content);

    public Task ClearAsync()
    {
        Content = null;
        return Task.CompletedTask;
    }
}

public sealed class FakeFileDrops : IFileDrops
{
    public event Action<IReadOnlyList<string>>? Dropped;

    public event Action<IReadOnlyList<string>, string>? DroppedOnExplorer;

    public void Drop(params string[] paths) => Dropped?.Invoke(paths);

    public void DropOnExplorer(string folder, params string[] paths) => DroppedOnExplorer?.Invoke(paths, folder);
}

public sealed class FakeShellLauncher : IShellLauncher
{
    public List<string> Opened { get; } = [];

    public bool Succeeds { get; set; } = true;

    public bool Open(string target)
    {
        Opened.Add(target);
        return Succeeds;
    }
}

// A clock that only moves when told to. Timers it creates never fire on their own; tests run due work directly.
public sealed class ManualClock : TimeProvider
{
    public DateTimeOffset Now { get; set; } = new(2026, 12, 9, 12, 0, 0, TimeSpan.Zero);

    public override DateTimeOffset GetUtcNow() => Now;

    public void Advance(TimeSpan time) => Now += time;

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period) => new IdleTimer();

    private sealed class IdleTimer : ITimer
    {
        public bool Change(TimeSpan dueTime, TimeSpan period) => true;

        public void Dispose()
        {
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}

// A folder under the system's temporary folder, deleted when disposed. A save still finishing in the background
// can hold a file open; the folder is then left for the system's temporary-file cleanup.
public sealed class TemporaryFolder : IDisposable
{
    public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "bugadillo-tests", Guid.NewGuid().ToString("N"));

    public TemporaryFolder() => Directory.CreateDirectory(Path);

    public string File(string name) => System.IO.Path.Combine(Path, name);

    public void Dispose()
    {
        try
        {
            Directory.Delete(Path, recursive: true);
        }
        catch (IOException)
        {
        }
    }
}
