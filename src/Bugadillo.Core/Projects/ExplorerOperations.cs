using System.Text;
using Bugadillo.Core.Dialogs;
using Bugadillo.Core.Documents;
using Bugadillo.Core.Files;
using Bugadillo.Core.Hosting;
using Bugadillo.Core.Markdown;
using Bugadillo.Core.Settings;
using Microsoft.Extensions.Logging;

namespace Bugadillo.Core.Projects;

// The project explorer's file operations for one window (docs/design.md, "Project explorer"): creating, renaming,
// moving, copying, and deleting, the clipboard, and undo and redo, which are kept per project and shared by the
// windows showing it. Open notes follow the files they show, and links can be updated when notes move. Failures are
// logged and shown, and stop the operation where it got to.
public sealed class ExplorerOperations(
    DialogService dialogs,
    OpenNotes notes,
    ExplorerTree tree,
    ProjectHistories histories,
    IRecycleBin recycleBin,
    IFileClipboard clipboard,
    UserData userData,
    ILogger<ExplorerOperations> logger)
{
    private const string UpdateLinksKeyPrefix = "doNotAsk.updateLinks.";
    private const string AlwaysUpdate = "update";
    private const string NeverUpdate = "leave";
    private const string True = "true";

    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);
    private static readonly byte[] ByteOrderMark = [0xEF, 0xBB, 0xBF];

    public bool CanUndo => History?.CanUndo == true;

    public bool CanRedo => History?.CanRedo == true;

    private ProjectHistory? History => tree.Root is { } root ? histories.For(root) : null;

    // The new file is selected. Null if it couldn't be created.
    public async Task<string?> CreateFileAsync(string folder, string name)
    {
        var path = Path.Combine(folder, ExplorerNames.ForNewFile(name));
        if (!await TryAsync("Couldn't Create", () => new FileStream(path, FileMode.CreateNew).Dispose()))
        {
            return null;
        }

        Finish(new CreatedStep(path), [path]);
        return path;
    }

    public async Task<string?> CreateFolderAsync(string folder, string name)
    {
        var path = Path.Combine(folder, name);
        if (!await TryAsync("Couldn't Create", () => CreateNewFolder(path)))
        {
            return null;
        }

        Finish(new CreatedStep(path), [path]);
        return path;
    }

    // The new name has been checked with ExplorerNames.CanUse.
    public async Task RenameAsync(string path, string name)
    {
        var renamed = Path.Combine(Path.GetDirectoryName(path)!, name);
        if (path != renamed)
        {
            await MoveItemsAsync([new PathMove(path, renamed)], replaced: []);
        }
    }

    // Dragging within the tree, or pasting what was cut. Nothing moves into itself.
    public async Task MoveAsync(IReadOnlyList<string> paths, string folder)
    {
        var movable = paths.Where(path => !ProjectPaths.Same(Path.GetDirectoryName(path)!, folder) && !IsSameOrWithin(folder, path)).ToList();
        if (await PlanAsync(movable, folder) is { } plan)
        {
            await MoveItemsAsync(plan.Moves, plan.Replaced);
        }
    }

    // Ctrl + dragging, pasting what was copied, or dropping files from Windows Explorer. A copy into its own folder
    // is named as Windows names it, without asking.
    public async Task CopyAsync(IReadOnlyList<string> paths, string folder)
    {
        var copyable = paths.Where(path => !IsSameOrWithin(folder, path) || ProjectPaths.Same(Path.GetDirectoryName(path)!, folder)).ToList();
        var recycled = new RecycledItems();
        if (await PlanAsync(copyable, folder) is not { } plan || !await RecycleAllAsync(plan.Replaced, recycled, "Couldn't Copy"))
        {
            return;
        }

        var created = new List<string>();
        foreach (var copy in plan.Moves)
        {
            if (!await TryAsync("Couldn't Copy", () => CopyPath(copy.From, copy.To)))
            {
                break;
            }

            created.Add(copy.To);
        }

        if (created.Count > 0 || plan.Replaced.Count > 0)
        {
            Finish(new CopiedStep(created, plan.Replaced) { Recycled = recycled }, created);
        }
    }

    // Delete moves to the Recycle Bin, which can be undone; Shift + Delete deletes for good, which can't. Each asks
    // first unless the user chose not to be asked again.
    public async Task DeleteAsync(IReadOnlyList<string> paths, bool permanently)
    {
        if (paths.Count == 0 || !await ConfirmDeleteAsync(paths, permanently))
        {
            return;
        }

        var recycled = new RecycledItems();
        var deleted = new List<string>();
        foreach (var path in paths)
        {
            if (!await TryAsync("Couldn't Delete", () => Delete(path, permanently, recycled)))
            {
                break;
            }

            deleted.Add(path);
        }

        Refresh(deleted);
        await notes.MarkMissingAsync(deleted);
        if (!permanently && deleted.Count > 0)
        {
            History?.Add(new RecycledStep(deleted) { Recycled = recycled });
        }
    }

    public Task CopyToClipboardAsync(IReadOnlyList<string> paths, bool cut) => paths.Count == 0 ? Task.CompletedTask : clipboard.SetAsync(paths, cut);

    // What was cut moves here, once; what was copied is copied here each time.
    public async Task PasteAsync(string folder)
    {
        if (await clipboard.GetAsync() is not { Paths.Count: > 0 } files)
        {
            return;
        }

        if (!files.IsCut)
        {
            await CopyAsync(files.Paths, folder);
            return;
        }

        await MoveAsync(files.Paths, folder);
        await clipboard.ClearAsync();
    }

    public async Task UndoAsync()
    {
        if (History is { NextUndo: { } step } history && await TryAsync("Couldn't Undo", () => RunAsync(step, undo: true)))
        {
            history.Undone();
        }

        await MarkMissingAsync(History?.NextRedo);
    }

    public async Task RedoAsync()
    {
        if (History is { NextRedo: { } step } history && await TryAsync("Couldn't Redo", () => RunAsync(step, undo: false)))
        {
            history.Redone();
        }

        await MarkMissingAsync(History?.NextUndo);
    }

    // Where each item goes, and what it replaces, after asking about each name clash. Null if canceled.
    private async Task<(IReadOnlyList<PathMove> Moves, IReadOnlyList<string> Replaced)?> PlanAsync(IReadOnlyList<string> paths, string folder)
    {
        var moves = new List<PathMove>();
        var replaced = new List<string>();
        var clashes = paths.Count(path => !ProjectPaths.Same(Path.GetDirectoryName(path)!, folder) && ExplorerNames.Exists(Path.Combine(folder, Path.GetFileName(path))));
        NameClashAnswer? forAll = null;
        foreach (var path in paths)
        {
            var name = Path.GetFileName(path);
            var target = Path.Combine(folder, name);
            var isFolder = Directory.Exists(path);
            if (ProjectPaths.Same(target, path))
            {
                moves.Add(new PathMove(path, ExplorerNames.FreeName(folder, name, isFolder)));
                continue;
            }

            if (!ExplorerNames.Exists(target))
            {
                moves.Add(new PathMove(path, target));
                continue;
            }

            clashes--;
            var answer = forAll;
            if (answer is null)
            {
                if (ExplorerDialogs.ToNameClash(await dialogs.ShowAsync(ExplorerDialogs.NameClash(target, moreFollow: clashes > 0))) is not { } choice)
                {
                    return null;
                }

                answer = choice.Answer;
                forAll = choice.ForAll ? choice.Answer : null;
            }

            switch (answer)
            {
                case NameClashAnswer.Replace:
                    replaced.Add(target);
                    moves.Add(new PathMove(path, target));
                    break;
                case NameClashAnswer.KeepBoth:
                    moves.Add(new PathMove(path, ExplorerNames.FreeName(folder, name, isFolder)));
                    break;
            }
        }

        return (moves, replaced);
    }

    private async Task MoveItemsAsync(IReadOnlyList<PathMove> moves, IReadOnlyList<string> replaced)
    {
        var recycled = new RecycledItems();
        if (!await RecycleAllAsync(replaced, recycled, "Couldn't Move"))
        {
            return;
        }

        var done = new List<PathMove>();
        foreach (var move in moves)
        {
            if (!await TryAsync("Couldn't Move", () => MovePath(move.From, move.To)))
            {
                break;
            }

            done.Add(move);
        }

        if (done.Count == 0 && replaced.Count == 0)
        {
            return;
        }

        await FollowAsync(done);
        var linksUpdated = done.Count > 0 && await UpdateLinksAsync(done, ask: true);
        Finish(new MovedStep(done, replaced, linksUpdated) { Recycled = recycled }, done.Select(move => move.To).ToList());
    }

    private async Task<bool> RecycleAllAsync(IReadOnlyList<string> paths, RecycledItems recycled, string failureTitle)
    {
        foreach (var path in paths)
        {
            if (!await TryAsync(failureTitle, () => recycled.Add(path, recycleBin.Recycle(path))))
            {
                return false;
            }
        }

        await notes.MarkMissingAsync(paths);
        return true;
    }

    // Notes open on any file an undone or redone step touched, and now gone, are crossed out without a message.
    private Task MarkMissingAsync(FileStep? step) => step switch
    {
        CreatedStep created => notes.MarkMissingAsync([created.Path]),
        RecycledStep recycled => notes.MarkMissingAsync(recycled.Paths),
        CopiedStep copied => notes.MarkMissingAsync([.. copied.Created, .. copied.Replaced]),
        MovedStep moved => notes.MarkMissingAsync(moved.Replaced),
        _ => Task.CompletedTask,
    };

    private async Task RunAsync(FileStep step, bool undo)
    {
        switch (step)
        {
            case CreatedStep created:
                SwapOut(step, undo ? [created.Path] : [], undo ? [] : [created.Path]);
                break;
            case RecycledStep recycled:
                SwapOut(step, undo ? [] : recycled.Paths, undo ? recycled.Paths : []);
                break;
            case CopiedStep copied:
                SwapOut(step, undo ? copied.Created : copied.Replaced, undo ? copied.Replaced : copied.Created);
                break;
            case MovedStep moved:
                await RunMoveAsync(moved, undo);
                break;
        }
    }

    private async Task RunMoveAsync(MovedStep step, bool undo)
    {
        var moves = undo ? step.Moves.Reverse().Select(move => new PathMove(move.To, move.From)).ToList() : step.Moves;
        if (!undo)
        {
            step.Replaced.ToList().ForEach(path => Recycle(step, path));
        }

        foreach (var move in moves)
        {
            MovePath(move.From, move.To);
        }

        if (undo)
        {
            step.Replaced.ToList().ForEach(path => Restore(step, path));
        }

        await FollowAsync(moves);
        Refresh(step.Replaced);
        if (step.LinksUpdated)
        {
            await UpdateLinksAsync(moves, ask: false);
        }
    }

    // Open notes, expanded folders, and the selection follow what moved.
    private async Task FollowAsync(IReadOnlyList<PathMove> moves)
    {
        await notes.MoveAsync(moves);
        foreach (var move in moves)
        {
            tree.Moved(move.From, move.To);
        }

        Refresh([.. moves.Select(move => move.From), .. moves.Select(move => move.To)]);
    }

    // Asks before looking, unless the project's answer was remembered: finding the links reads every note in the
    // project, which can take a while in a large one, so the user decides whether it's worth doing now (the
    // engineer's choice). True if any links were updated.
    private async Task<bool> UpdateLinksAsync(IReadOnlyList<PathMove> moves, bool ask)
    {
        if (tree.Root is not { } root || (ask && !await ConfirmUpdateLinksAsync(root, moves)))
        {
            return false;
        }

        var changes = await LinkChangesAsync(root, moves);
        if (changes.Count == 0)
        {
            return false;
        }

        foreach (var change in changes)
        {
            if (notes.Find(change.Path) is { } open)
            {
                open.Text.Edit(change.Edits);
            }
            else
            {
                await TryAsync("Couldn't Update Links", () => WriteEditsAsync(change.Path, change.Edits));
            }
        }

        return true;
    }

    // Every note in the project whose links the moves change, read from the editor when it's open.
    private async Task<IReadOnlyList<(string Path, IReadOnlyList<TextEdit> Edits)>> LinkChangesAsync(string root, IReadOnlyList<PathMove> moves)
    {
        var changes = new List<(string, IReadOnlyList<TextEdit>)>();
        foreach (var path in NoteFiles.In(root))
        {
            var oldPath = LinkRewriter.Moved(path, moves.Select(move => new PathMove(move.To, move.From)).ToList());
            if ((notes.Find(path)?.Text.Text ?? await ReadNoteAsync(path)) is not { } text)
            {
                continue;
            }

            var edits = LinkRewriter.Edits(text, oldPath, path, moves);
            if (edits.Count > 0)
            {
                changes.Add((path, edits));
            }
        }

        return changes;
    }

    private async Task<bool> ConfirmUpdateLinksAsync(string root, IReadOnlyList<PathMove> moves)
    {
        var key = UpdateLinksKeyPrefix + ProjectPaths.IdOf(root);
        switch (userData.State.Get(key))
        {
            case AlwaysUpdate:
                return true;
            case NeverUpdate:
                return false;
        }

        var result = await dialogs.ShowAsync(ExplorerDialogs.UpdateLinks(moves.Select(move => move.To).ToList()));
        var update = ExplorerDialogs.ToUpdateLinks(result);
        if (result?.IsChecked(ExplorerDialogs.DoNotAskAgain) == true)
        {
            userData.State.Set(key, update ? AlwaysUpdate : NeverUpdate);
            await UserFiles.SaveAsync(userData.State, dialogs, logger);
        }

        return update;
    }

    private async Task<bool> ConfirmDeleteAsync(IReadOnlyList<string> paths, bool permanently)
    {
        var key = permanently ? UserData.DeleteWithoutAskingKey : UserData.RecycleWithoutAskingKey;
        if (userData.State.Get(key) == True)
        {
            return true;
        }

        var result = await dialogs.ShowAsync(permanently ? ExplorerDialogs.DeletePermanently(paths) : ExplorerDialogs.MoveToRecycleBin(paths));
        var confirmed = permanently ? ExplorerDialogs.ToDeletePermanently(result) : ExplorerDialogs.ToMoveToRecycleBin(result);
        if (confirmed && result!.IsChecked(ExplorerDialogs.DoNotAskAgain))
        {
            userData.State.Set(key, True);
            await UserFiles.SaveAsync(userData.State, dialogs, logger);
        }

        return confirmed;
    }

    private void Finish(FileStep step, IReadOnlyList<string> select)
    {
        History?.Add(step);
        Refresh(select);
        tree.Select(select);
    }

    // The tree reads the folders again now, rather than when the watcher gets to them.
    private void Refresh(IEnumerable<string> paths)
    {
        foreach (var folder in paths.Select(path => Path.GetDirectoryName(path)!).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            tree.Refresh(folder);
        }
    }

    // Recycles some of a step's items and puts others back. A copy that replaced an item has the same path as it, so
    // the keys to restore are taken before recycling adds new ones.
    private void SwapOut(FileStep step, IReadOnlyList<string> recycle, IReadOnlyList<string> restore)
    {
        var keys = restore.Select(path => (Path: path, Key: step.Recycled.Take(path))).ToList();
        foreach (var path in recycle)
        {
            Recycle(step, path);
        }

        foreach (var (path, key) in keys)
        {
            RestoreKey(path, key);
        }

        Refresh([.. recycle, .. restore]);
    }

    private void Recycle(FileStep step, string path) => step.Recycled.Add(path, recycleBin.Recycle(path));

    private void Restore(FileStep step, string path) => RestoreKey(path, step.Recycled.Take(path));

    private void RestoreKey(string path, string? key)
    {
        if (key is null || !recycleBin.Restore(key))
        {
            throw new IOException($"\"{Path.GetFileName(path)}\" is no longer in the Recycle Bin, or its place is taken.");
        }
    }

    private async Task<bool> TryAsync(string failureTitle, Func<Task> action)
    {
        try
        {
            await action();
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            logger.LogError(exception, "{Title}", failureTitle);
            await dialogs.ShowAsync(FileDialogs.Message(failureTitle, exception.Message));
            return false;
        }
    }

    private Task<bool> TryAsync(string failureTitle, Action action) => TryAsync(failureTitle, () =>
    {
        action();
        return Task.CompletedTask;
    });

    private static void CreateNewFolder(string path)
    {
        if (ExplorerNames.Exists(path))
        {
            throw new IOException($"\"{Path.GetFileName(path)}\" already exists.");
        }

        Directory.CreateDirectory(path);
    }

    private void Delete(string path, bool permanently, RecycledItems recycled)
    {
        if (!permanently)
        {
            recycled.Add(path, recycleBin.Recycle(path));
        }
        else if (Directory.Exists(path))
        {
            Directory.Delete(path, recursive: true);
        }
        else
        {
            File.Delete(path);
        }
    }

    // A folder can't be moved to another drive in one step, so it's copied, then deleted.
    private static void MovePath(string from, string to)
    {
        if (File.Exists(from))
        {
            File.Move(from, to);
        }
        else if (string.Equals(Path.GetPathRoot(from), Path.GetPathRoot(to), StringComparison.OrdinalIgnoreCase))
        {
            Directory.Move(from, to);
        }
        else
        {
            CopyPath(from, to);
            Directory.Delete(from, recursive: true);
        }
    }

    private static void CopyPath(string from, string to)
    {
        if (File.Exists(from))
        {
            File.Copy(from, to);
            return;
        }

        Directory.CreateDirectory(to);
        foreach (var entry in new DirectoryInfo(from).EnumerateFileSystemInfos())
        {
            CopyPath(entry.FullName, Path.Combine(to, entry.Name));
        }
    }

    private static bool IsSameOrWithin(string path, string folder) => ProjectPaths.Same(path, folder) || ProjectPaths.IsWithin(path, folder);

    // Null if it can't be read as UTF-8, so it's left alone.
    private async Task<string?> ReadNoteAsync(string path)
    {
        try
        {
            var bytes = await File.ReadAllBytesAsync(path);
            var start = bytes.AsSpan().StartsWith(ByteOrderMark) ? ByteOrderMark.Length : 0;
            return StrictUtf8.GetString(bytes, start, bytes.Length - start);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or DecoderFallbackException)
        {
            logger.LogWarning(exception, "Couldn't read {Path} to update its links.", path);
            return null;
        }
    }

    // Edits the file's text as it is, keeping its line endings and byte order mark.
    private static async Task WriteEditsAsync(string path, IReadOnlyList<TextEdit> edits)
    {
        var bytes = await File.ReadAllBytesAsync(path);
        var hasMark = bytes.AsSpan().StartsWith(ByteOrderMark);
        var text = StrictUtf8.GetString(bytes, hasMark ? ByteOrderMark.Length : 0, bytes.Length - (hasMark ? ByteOrderMark.Length : 0));
        var result = new StringBuilder(text);
        foreach (var edit in edits.Reverse())
        {
            result.Remove(edit.From, edit.To - edit.From).Insert(edit.From, edit.Insert);
        }

        var encoded = StrictUtf8.GetBytes(result.ToString());
        await File.WriteAllBytesAsync(path, hasMark ? [.. ByteOrderMark, .. encoded] : encoded);
    }
}
