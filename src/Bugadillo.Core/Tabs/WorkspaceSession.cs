using Bugadillo.Core.Dialogs;
using Bugadillo.Core.Documents;
using Bugadillo.Core.Files;
using Bugadillo.Core.Sessions;

namespace Bugadillo.Core.Tabs;

// Recording this window for the session, and reopening it from the session at launch. See docs/design.md,
// "Session restore".
public sealed partial class Workspace
{
    // Reads where a note tab's editor is now; set by the UI. Null when it can't be read.
    public Func<Tab, Task<TabPlacement?>>? ReadPlacement { get; set; }

    // The window as it is now, with the cursor and scroll positions read fresh from the editors.
    public async Task<SavedWindow> CaptureAsync(bool keepUnsaved)
    {
        SavedWindow? captured = null;
        await dispatch(async () =>
        {
            await RefreshPlacementsAsync();
            captured = Capture(keepUnsaved);
        });
        return captured!;
    }

    // The window as it is now, with the positions last read. Only notes saved to a file are kept unless keepUnsaved:
    // then untitled notes are kept too, and each note names its recovery copy, for a crash or a Windows restart.
    // The recovery tab isn't kept; it's made again from the copies at the next launch.
    public SavedWindow Capture(bool keepUnsaved) =>
        new(Save(Layout.Root, keepUnsaved), Groups.ToList().IndexOf(ActiveGroup), window.Frame, window.DesktopId);

    private async Task RefreshPlacementsAsync()
    {
        if (ReadPlacement is null)
        {
            return;
        }

        foreach (var tab in AllTabs.Where(tab => tab.IsNote).ToList())
        {
            if (await ReadPlacement(tab) is { } placement)
            {
                tab.Placement = placement;
            }
        }
    }

    private static SavedNode Save(LayoutNode node, bool keepUnsaved) => node switch
    {
        LayoutSplit split => new SavedSplit(split.Orientation, split.Children.Select(child => Save(child, keepUnsaved)).ToList(), split.ChildSizes.ToList()),
        _ => Save((TabGroup)node, keepUnsaved),
    };

    private static SavedGroup Save(TabGroup group, bool keepUnsaved)
    {
        var saved = new List<SavedTab>();
        var active = -1;
        foreach (var tab in group.Tabs)
        {
            if (Save(tab, keepUnsaved) is not { } savedTab)
            {
                continue;
            }

            if (tab == group.Active)
            {
                active = saved.Count;
            }

            saved.Add(savedTab);
        }

        return new SavedGroup(saved, active);
    }

    private static SavedTab? Save(Tab tab, bool keepUnsaved) => tab.Kind switch
    {
        TabKind.NewTab => new SavedTab(TabKind.NewTab, IsPinned: tab.IsPinned),
        TabKind.ProjectSettings when tab.Document!.NotePath is { } path => new SavedTab(TabKind.ProjectSettings, path, IsPinned: tab.IsPinned),
        TabKind.Note when keepUnsaved || tab.Document!.NotePath is not null =>
            new SavedTab(TabKind.Note, tab.Document!.NotePath, keepUnsaved ? tab.Document.RecoveryId : null, tab.IsPinned, tab.Placement),
        _ => null,
    };

    // Rebuilds the window from the session, taking turns with the other windows reopening (see SessionRestore).
    // The first window then shows the copies left over, and reports the files that couldn't be reopened.
    private async Task RestoreAsync(SavedWindow saved)
    {
        await restore.WaitTurnAsync();
        try
        {
            restore.RecoveryLoad ??= ListRecoveryCopiesAsync();
            await restore.RecoveryLoad;
            var documents = new List<NoteDocument?>();
            await OpenSavedNotesAsync(saved.Layout, documents);
            ShowRestored(saved, documents);
        }
        finally
        {
            restore.EndTurn();
            restore.WindowDone();
        }

        if (!restore.IsFirst(saved))
        {
            return;
        }

        await restore.AllWindowsDone;
        if (RecoveryCopies.Count > 0)
        {
            Add(new Tab(TabKind.Recovery, null), ActiveGroup, after: null);
        }

        if (restore.Missing.Count > 0)
        {
            await dialogs.ShowAsync(FileDialogs.CouldNotReopen(restore.Missing));
        }
    }

    // Each note tab's note, held for it, in layout order; null for one that couldn't be reopened.
    private async Task OpenSavedNotesAsync(SavedNode node, List<NoteDocument?> documents)
    {
        switch (node)
        {
            case SavedSplit split:
                foreach (var child in split.Children)
                {
                    await OpenSavedNotesAsync(child, documents);
                }

                break;
            case SavedGroup group:
                foreach (var tab in group.Tabs.Where(tab => tab.Kind == TabKind.Note))
                {
                    documents.Add(await OpenSavedNoteAsync(tab));
                }

                break;
        }
    }

    // A note already reopened for another tab is shared. Otherwise a recovery copy of the tab's unsaved changes comes
    // back in place, and failing that, the file is opened. An untitled note with no copy had nothing to keep.
    private async Task<NoteDocument?> OpenSavedNoteAsync(SavedTab saved)
    {
        if (saved.RecoveryId is { } id)
        {
            if (notes.FindByRecoveryId(id) is { } shared)
            {
                return notes.Hold(shared);
            }

            if (RecoveryCopies.FirstOrDefault(copy => copy.Key.Id == id) is { } copy && await RestoreCopyAsync(copy, reportError: false) is { } restored)
            {
                return restored;
            }
        }

        if (saved.Path is not { } path)
        {
            return null;
        }

        if (!File.Exists(path))
        {
            restore.AddMissing(path);
            return null;
        }

        return await notes.OpenAsync(path, dialogs, dispatch, rememberRecent: false);
    }

    private void ShowRestored(SavedWindow saved, IReadOnlyList<NoteDocument?> documents)
    {
        var opened = new Queue<NoteDocument?>(documents);
        if (Build(saved.Layout, opened, documents.OfType<NoteDocument>().ToList()) is not { } root)
        {
            NewTab();
            return;
        }

        Layout.Reset(root);
        recentGroups.Clear();
        recentGroups.AddRange(Groups);
        var group = Groups[Math.Clamp(saved.ActiveGroup, 0, Groups.Count - 1)];
        Activate(group.Active!, remember: true);
    }

    // Null for a part left with no tabs. A split left with one part gives its place to that part, and a part that's a
    // split running the same way joins its parent's children.
    private LayoutNode? Build(SavedNode node, Queue<NoteDocument?> opened, IReadOnlyList<NoteDocument> windowNotes) => node switch
    {
        SavedSplit split => Build(split, opened, windowNotes),
        _ => Build((SavedGroup)node, opened, windowNotes),
    };

    private LayoutNode? Build(SavedSplit saved, Queue<NoteDocument?> opened, IReadOnlyList<NoteDocument> windowNotes)
    {
        var parts = new List<(LayoutNode Node, double Size)>();
        for (var index = 0; index < saved.Children.Count; index++)
        {
            var size = index < saved.Sizes.Count ? saved.Sizes[index] : 0;
            switch (Build(saved.Children[index], opened, windowNotes))
            {
                case LayoutSplit inner when inner.Orientation == saved.Orientation:
                    parts.AddRange(inner.Children.Zip(inner.Sizes, (child, share) => (child, share * size)));
                    break;
                case { } built:
                    parts.Add((built, size));
                    break;
            }
        }

        if (parts.Count <= 1)
        {
            return parts.Count == 0 ? null : parts[0].Node;
        }

        var total = parts.Sum(part => part.Size);
        var split = new LayoutSplit(saved.Orientation);
        foreach (var (part, size) in parts)
        {
            split.Insert(split.Children.Count, part, total > 0 ? size / total : 1.0 / parts.Count);
        }

        return split;
    }

    private TabGroup? Build(SavedGroup saved, Queue<NoteDocument?> opened, IReadOnlyList<NoteDocument> windowNotes)
    {
        var group = new TabGroup();
        Tab? active = null;
        for (var index = 0; index < saved.Tabs.Count; index++)
        {
            if (Build(saved.Tabs[index], opened, windowNotes) is not { } tab)
            {
                continue;
            }

            Watch(tab);
            group.InsertAt(tab, -1);
            if (index <= saved.ActiveTab || active is null)
            {
                active = tab;
            }
        }

        if (active is null)
        {
            return null;
        }

        group.Activate(active);
        return group;
    }

    private static Tab? Build(SavedTab saved, Queue<NoteDocument?> opened, IReadOnlyList<NoteDocument> windowNotes)
    {
        var tab = saved.Kind switch
        {
            TabKind.NewTab => new Tab(TabKind.NewTab, null),
            TabKind.Note when opened.Dequeue() is { } note => new Tab(TabKind.Note, note) { StartPlacement = saved.Placement, Placement = saved.Placement },
            TabKind.ProjectSettings when saved.Path is { } path && windowNotes.FirstOrDefault(note => note.NotePath is { } notePath && RecentItems.SamePath(notePath, path)) is { } note =>
                new Tab(TabKind.ProjectSettings, note),
            _ => null,
        };
        if (tab is not null)
        {
            tab.IsPinned = saved.IsPinned;
        }

        return tab;
    }
}
