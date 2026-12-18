using Bugadillo.Core.Display;
using Bugadillo.Core.Files;
using Bugadillo.Core.Markdown;
using Bugadillo.Core.Settings;

namespace Bugadillo.Core.Projects;

// One row of the tree as drawn: an item and how deep it is (0 for the root's own items).
public sealed record ExplorerItem(string Path, string Name, bool IsFolder, int Depth, bool IsExpanded);

// One window's project explorer: the open project, which of its folders are expanded, the selected item, and the
// name filter. Folders are read when first shown and read again when the watcher says they changed. Expanded
// folders are kept as paths relative to the root, so they can be saved with the project. Show All Files is the
// window layout's. See docs/design.md, "Project explorer".
public sealed class ExplorerTree : IDisposable
{
    private const string TitleKey = "title";

    private readonly object gate = new();
    private readonly Dictionary<string, IReadOnlyList<Entry>> entries = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> expanded = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> selection = new(StringComparer.OrdinalIgnoreCase);
    private string? anchor;
    private readonly IFolderWatcher watcher;
    private readonly WindowLayout layout;
    private IDisposable? watch;
    private bool showAllFiles;

    public ExplorerTree(IFolderWatcher watcher, WindowLayout layout)
    {
        this.watcher = watcher;
        this.layout = layout;
        showAllFiles = layout.ShowAllFiles;
        layout.Changed += OnLayoutChanged;
    }

    // The tree's content changed. Raised on a background thread when files change on disk.
    public event Action? Changed;

    public string? Root { get; private set; }

    // The project file's title, or the project folder's name.
    public string Title { get; private set; } = "";

    // The cursor: where the keys move from, what Enter opens, where new items go, and where a new selection starts.
    // It stays when the selection is cleared, and is null when nothing has been chosen (or after clicking the tree's
    // empty space), which means the project's top folder.
    public string? Selected { get; private set; }

    // Every selected item that's in the tree as drawn, in tree order.
    public IReadOnlyList<string> SelectedPaths => Items().Where(item => selection.Contains(item.Path)).Select(item => item.Path).ToList();

    public string Filter { get; private set; } = "";

    public IReadOnlyList<string> ExpandedFolders => expanded.Order(StringComparer.OrdinalIgnoreCase).ToList();

    public void Open(string root, IEnumerable<string> expandedFolders)
    {
        Close();
        Root = ProjectPaths.Normalize(root);
        Title = ReadTitle(Root);
        expanded.UnionWith(expandedFolders);
        watch = watcher.Watch(Root, OnFolderChanged);
        Changed?.Invoke();
    }

    public void Close()
    {
        watch?.Dispose();
        watch = null;
        Root = null;
        Title = "";
        Selected = null;
        selection.Clear();
        anchor = null;
        Filter = "";
        expanded.Clear();
        lock (gate)
        {
            entries.Clear();
        }

        Changed?.Invoke();
    }

    // The rows to draw, in order. With a filter, only matching items and the folders leading to them, expanded.
    public IReadOnlyList<ExplorerItem> Items()
    {
        var items = new List<ExplorerItem>();
        if (Root is null)
        {
            return items;
        }

        if (Filter.Length > 0)
        {
            AddMatches(Root, 0, items);
        }
        else
        {
            AddExpanded(Root, 0, items);
        }

        return items;
    }

    public bool IsExpanded(string folder) => expanded.Contains(Relative(folder));

    public bool IsSelected(string path) => selection.Contains(ProjectPaths.Normalize(path));

    // Selects only this item.
    public void Select(string path)
    {
        path = ProjectPaths.Normalize(path);
        Selected = path;
        anchor = path;
        selection.Clear();
        selection.Add(path);
        Changed?.Invoke();
    }

    // Selects these items (such as the ones just pasted), focusing the first. Nothing changes if there are none.
    public void Select(IReadOnlyList<string> paths)
    {
        if (paths.Count == 0)
        {
            return;
        }

        foreach (var path in paths)
        {
            Reveal(path);
        }

        Select(paths[0]);
        selection.UnionWith(paths.Select(ProjectPaths.Normalize));
        Changed?.Invoke();
    }

    // Esc: nothing is selected, but the cursor stays where it was.
    public void ClearSelection()
    {
        selection.Clear();
        Changed?.Invoke();
    }

    // Clicking the tree's empty space: nothing is selected, and the cursor goes back to the project's top folder.
    public void ClearCursor()
    {
        selection.Clear();
        Selected = null;
        anchor = null;
        Changed?.Invoke();
    }

    // Ctrl + Up and Down move the cursor without changing the selection.
    public void MoveCursor(int step)
    {
        var items = Items();
        var index = Selected is { } selected ? items.ToList().FindIndex(item => ProjectPaths.Same(item.Path, selected)) : -1;
        if (items.Count == 0)
        {
            return;
        }

        Selected = items[index < 0 ? 0 : Math.Clamp(index + step, 0, items.Count - 1)].Path;
        Changed?.Invoke();
    }

    // Ctrl + click: adds the item to the selection, or takes it out.
    public void ToggleSelected(string path)
    {
        path = ProjectPaths.Normalize(path);
        if (!selection.Remove(path))
        {
            selection.Add(path);
        }

        Selected = path;
        anchor = path;
        Changed?.Invoke();
    }

    // Shift + click, or Shift with the keys: everything from the anchor to this item.
    public void SelectRange(string path)
    {
        path = ProjectPaths.Normalize(path);
        var items = Items().Select(item => item.Path).ToList();
        var from = anchor is null ? -1 : items.FindIndex(item => ProjectPaths.Same(item, anchor));
        var to = items.FindIndex(item => ProjectPaths.Same(item, path));
        if (from < 0 || to < 0)
        {
            Select(path);
            return;
        }

        selection.Clear();
        selection.UnionWith(items.GetRange(Math.Min(from, to), Math.Abs(to - from) + 1));
        Selected = path;
        Changed?.Invoke();
    }

    // Ctrl + A: every item in the tree as drawn.
    public void SelectAll()
    {
        selection.UnionWith(Items().Select(item => item.Path));
        Changed?.Invoke();
    }

    // Expands the folders leading to the item, so it's drawn.
    public void Reveal(string path)
    {
        if (Root is not { } root || !ProjectPaths.IsWithin(path, root))
        {
            return;
        }

        for (var folder = Path.GetDirectoryName(ProjectPaths.Normalize(path)); folder is not null && !ProjectPaths.Same(folder, root); folder = Path.GetDirectoryName(folder))
        {
            expanded.Add(Relative(folder));
        }

        Changed?.Invoke();
    }

    // A folder or file was renamed or moved: its expanded folders and selection follow it.
    public void Moved(string from, string to)
    {
        var oldRelative = Relative(from);
        foreach (var folder in expanded.Where(folder => IsSameOrInside(folder, oldRelative)).ToList())
        {
            expanded.Remove(folder);
            expanded.Add(Path.Combine(Relative(to), folder[oldRelative.Length..].TrimStart(Path.DirectorySeparatorChar)));
        }

        foreach (var path in selection.Where(path => IsSameOrInside(path, from)).ToList())
        {
            selection.Remove(path);
            selection.Add(Path.Combine(to, path[from.Length..].TrimStart(Path.DirectorySeparatorChar)));
        }

        if (Selected is { } selected && IsSameOrInside(selected, from))
        {
            Selected = Path.Combine(to, selected[from.Length..].TrimStart(Path.DirectorySeparatorChar));
        }

        Changed?.Invoke();
    }

    public void Toggle(string folder)
    {
        if (!expanded.Remove(Relative(folder)))
        {
            expanded.Add(Relative(folder));
        }

        Changed?.Invoke();
    }

    // Ctrl + Right: every folder, all the way down.
    public void ExpandAll()
    {
        if (Root is not null)
        {
            ExpandBelow(Root);
            Changed?.Invoke();
        }
    }

    // Ctrl + Left.
    public void CollapseAll()
    {
        expanded.Clear();
        if (Selected is { } selected && Root is { } root && !IsTopLevel(selected, root))
        {
            Select(Path.Combine(root, Relative(selected).Split(Path.DirectorySeparatorChar)[0]));
            return;
        }

        Changed?.Invoke();
    }

    // A folder's entries changed: they're read again when next drawn.
    public void Refresh(string folder) => OnFolderChanged(folder);

    public void SetFilter(string filter)
    {
        Filter = filter.Trim();
        Changed?.Invoke();
    }

    public void SelectNext(bool extend = false) => MoveSelection(1, extend);

    public void SelectPrevious(bool extend = false) => MoveSelection(-1, extend);

    public void SelectFirst() => SelectAt(0);

    public void SelectLast() => SelectAt(Items().Count - 1);

    // Left: an expanded folder collapses; anything else selects the folder it's in.
    public void SelectLeft()
    {
        if (SelectedItem() is not { } item || Root is not { } root)
        {
            SelectFirst();
            return;
        }

        if (item is { IsFolder: true, IsExpanded: true } && Filter.Length == 0)
        {
            Toggle(item.Path);
        }
        else if (!IsTopLevel(item.Path, root))
        {
            Select(Path.GetDirectoryName(item.Path)!);
        }
    }

    // Right: a collapsed folder expands; anything else moves to the next item.
    public void SelectRight()
    {
        if (SelectedItem() is { IsFolder: true, IsExpanded: false } item && Filter.Length == 0)
        {
            Toggle(item.Path);
        }
        else
        {
            SelectNext();
        }
    }

    public void Dispose()
    {
        layout.Changed -= OnLayoutChanged;
        watch?.Dispose();
        watch = null;
    }

    private void OnLayoutChanged()
    {
        if (showAllFiles != layout.ShowAllFiles)
        {
            showAllFiles = layout.ShowAllFiles;
            Changed?.Invoke();
        }
    }

    private ExplorerItem? SelectedItem() =>
        Selected is { } selected ? Items().FirstOrDefault(item => ProjectPaths.Same(item.Path, selected)) : null;

    private void MoveSelection(int step, bool extend)
    {
        var items = Items();
        var index = Selected is { } selected ? items.ToList().FindIndex(item => ProjectPaths.Same(item.Path, selected)) : -1;
        var target = index < 0 ? 0 : Math.Clamp(index + step, 0, items.Count - 1);
        if (extend && index >= 0)
        {
            SelectRange(items[target].Path);
            return;
        }

        SelectAt(target);
    }

    private static bool IsSameOrInside(string path, string folder) =>
        string.Equals(path, folder, StringComparison.OrdinalIgnoreCase) ||
        path.StartsWith(folder.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

    private void SelectAt(int index)
    {
        var items = Items();
        if (index >= 0 && index < items.Count)
        {
            Select(items[index].Path);
        }
    }

    private void AddExpanded(string folder, int depth, List<ExplorerItem> items)
    {
        foreach (var entry in EntriesOf(folder))
        {
            var isExpanded = entry.IsFolder && IsExpanded(entry.Path);
            items.Add(new ExplorerItem(entry.Path, entry.Name, entry.IsFolder, depth, isExpanded));
            if (isExpanded)
            {
                AddExpanded(entry.Path, depth + 1, items);
            }
        }
    }

    // True if anything in the folder matched.
    private bool AddMatches(string folder, int depth, List<ExplorerItem> items)
    {
        var found = false;
        foreach (var entry in EntriesOf(folder))
        {
            var isMatch = entry.Name.Contains(Filter, StringComparison.OrdinalIgnoreCase);
            if (!entry.IsFolder)
            {
                if (isMatch)
                {
                    items.Add(new ExplorerItem(entry.Path, entry.Name, IsFolder: false, depth, IsExpanded: false));
                    found = true;
                }

                continue;
            }

            var row = items.Count;
            var inside = AddMatches(entry.Path, depth + 1, items);
            if (inside || isMatch)
            {
                items.Insert(row, new ExplorerItem(entry.Path, entry.Name, IsFolder: true, depth, IsExpanded: inside));
                found = true;
            }
        }

        return found;
    }

    private void ExpandBelow(string folder)
    {
        foreach (var entry in EntriesOf(folder).Where(entry => entry.IsFolder))
        {
            expanded.Add(Relative(entry.Path));
            ExpandBelow(entry.Path);
        }
    }

    // Folders first, then files, each in natural order (2 before 10), as Windows lists them.
    private IReadOnlyList<Entry> EntriesOf(string folder)
    {
        lock (gate)
        {
            if (entries.TryGetValue(folder, out var cached))
            {
                return Visible(folder, cached);
            }
        }

        var read = Read(folder);
        lock (gate)
        {
            entries[folder] = read;
        }

        return Visible(folder, read);
    }

    private IReadOnlyList<Entry> Visible(string folder, IReadOnlyList<Entry> all)
    {
        var isInRoot = Root is { } root && ProjectPaths.Same(folder, root);
        return all.Where(entry => ExplorerVisibility.IsShown(entry.Name, entry.IsFolder, isInRoot, showAllFiles)).ToList();
    }

    // A folder that can't be read (gone, or not allowed) shows as empty.
    private static IReadOnlyList<Entry> Read(string folder)
    {
        try
        {
            var directory = new DirectoryInfo(folder);
            var folders = directory.EnumerateDirectories().Select(child => new Entry(child.FullName, child.Name, IsFolder: true));
            var files = directory.EnumerateFiles().Select(child => new Entry(child.FullName, child.Name, IsFolder: false));
            return [.. folders.OrderBy(entry => entry.Name, NaturalComparer.Instance), .. files.OrderBy(entry => entry.Name, NaturalComparer.Instance)];
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    private void OnFolderChanged(string folder)
    {
        lock (gate)
        {
            if (Root is { } root && ProjectPaths.Same(folder, root))
            {
                Title = ReadTitle(root);
                entries.Clear();
            }
            else
            {
                entries.Remove(ProjectPaths.Normalize(folder));
            }
        }

        Changed?.Invoke();
    }

    private string Relative(string path) => Root is { } root ? Path.GetRelativePath(root, ProjectPaths.Normalize(path)) : path;

    private static bool IsTopLevel(string path, string root) => ProjectPaths.Same(Path.GetDirectoryName(ProjectPaths.Normalize(path)) ?? root, root);

    // A project file that can't be read leaves the project folder's name.
    private static string ReadTitle(string root)
    {
        var name = Path.GetFileName(root) is { Length: > 0 } folderName ? folderName : root;
        try
        {
            var path = ProjectFile.In(root);
            return File.Exists(path) && YamlSettingsFile.Parse(path, File.ReadAllText(path)).Get(TitleKey) is { Length: > 0 } title ? title : name;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return name;
        }
    }

    private sealed record Entry(string Path, string Name, bool IsFolder);
}
