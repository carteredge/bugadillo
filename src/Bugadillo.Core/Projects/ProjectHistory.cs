using Bugadillo.Core.Files;

namespace Bugadillo.Core.Projects;

// The Recycle Bin's keys for the items a step recycled, so undo and redo put back exactly those items.
public sealed class RecycledItems
{
    private readonly Dictionary<string, string> keys = new(StringComparer.OrdinalIgnoreCase);

    public void Add(string path, string key) => keys[path] = key;

    // Null if the step didn't recycle the path.
    public string? Take(string path) => keys.Remove(path, out var key) ? key : null;
}

// One undoable change to a project's files (docs/design.md, "Project explorer"). Replaced items were moved to the
// Recycle Bin to make room, so undoing puts them back.
public abstract record FileStep
{
    public RecycledItems Recycled { get; init; } = new();
}

public sealed record CreatedStep(string Path) : FileStep;

public sealed record MovedStep(IReadOnlyList<PathMove> Moves, IReadOnlyList<string> Replaced, bool LinksUpdated) : FileStep;

public sealed record CopiedStep(IReadOnlyList<string> Created, IReadOnlyList<string> Replaced) : FileStep;

public sealed record RecycledStep(IReadOnlyList<string> Paths) : FileStep;

// A project's undo and redo, for this run of the app. A new change clears what could be redone.
public sealed class ProjectHistory
{
    private readonly Stack<FileStep> undo = new();
    private readonly Stack<FileStep> redo = new();

    public bool CanUndo => undo.Count > 0;

    public bool CanRedo => redo.Count > 0;

    public void Add(FileStep step)
    {
        undo.Push(step);
        redo.Clear();
    }

    public FileStep? NextUndo => undo.TryPeek(out var step) ? step : null;

    public FileStep? NextRedo => redo.TryPeek(out var step) ? step : null;

    // The next step was undone: it can be redone.
    public void Undone() => redo.Push(undo.Pop());

    public void Redone() => undo.Push(redo.Pop());
}

// Every project's history, shared by the windows showing it, for this run of the app.
public sealed class ProjectHistories
{
    private readonly Dictionary<string, ProjectHistory> histories = new(StringComparer.OrdinalIgnoreCase);

    public ProjectHistory For(string root)
    {
        var key = ProjectPaths.Normalize(root);
        if (!histories.TryGetValue(key, out var history))
        {
            history = new ProjectHistory();
            histories[key] = history;
        }

        return history;
    }
}
