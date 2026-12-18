using Bugadillo.Core.Dialogs;
using Bugadillo.Core.Documents;
using Bugadillo.Core.Files;
using Bugadillo.Core.Hosting;
using Bugadillo.Core.Projects;
using Bugadillo.Core.Sessions;
using Bugadillo.Core.Settings;
using Microsoft.Extensions.Logging;

namespace Bugadillo.Core.Tabs;

// A window's tab groups and their tabs: opening, closing, switching, pinning, duplicating, splitting, and moving
// them, and the window-wide file commands (Save All, the unsaved-changes check on closing, dropped files, saving
// when the window loses focus). The notes themselves are shared through OpenNotes, so a note open in two tabs is
// one document. Commands without a tab act on the active group, the one holding the active tab. Recording and
// reopening the window for the session is in WorkspaceSession.cs, and the window's open project in
// WorkspaceProject.cs.
public sealed partial class Workspace : IDisposable
{
    private const string WindowTitleSuffix = " — Bugadillo";
    private const string UnsavedMarker = "● ";
    private const string DropSaveFirstReason = "Links to dropped files are relative to the note's folder.";

    private readonly DialogService dialogs;
    private readonly ISystemFileDialogs fileDialogs;
    private readonly IWindowHost window;
    private readonly IFileDrops drops;
    private readonly OpenNotes notes;
    private readonly OpenWindows windows;
    private readonly IWindowOpener opener;
    private readonly UserData userData;
    private readonly SavingSettings saving;
    private readonly SessionRestore restore;
    private readonly SessionRecorder recorder;
    private readonly ExplorerTree explorer;
    private readonly OpenProjects projects;
    private readonly IShellLauncher shell;
    private readonly ILogger<Workspace> logger;
    private readonly Stack<ClosedTab> closed = new();
    private readonly List<TabGroup> recentGroups = [];
    private Func<Func<Task>, Task> dispatch = work => work();
    private int cycleStep;
    private bool isStarted;
    private bool isDisposed;

    public Workspace(
        DialogService dialogs,
        ISystemFileDialogs fileDialogs,
        IWindowHost window,
        IFileDrops drops,
        OpenNotes notes,
        OpenWindows windows,
        IWindowOpener opener,
        UserData userData,
        SavingSettings saving,
        SessionRestore restore,
        SessionRecorder recorder,
        ExplorerTree explorer,
        OpenProjects projects,
        IShellLauncher shell,
        ILogger<Workspace> logger)
    {
        this.dialogs = dialogs;
        this.fileDialogs = fileDialogs;
        this.window = window;
        this.drops = drops;
        this.notes = notes;
        this.windows = windows;
        this.opener = opener;
        this.userData = userData;
        this.saving = saving;
        this.restore = restore;
        this.recorder = recorder;
        this.explorer = explorer;
        this.projects = projects;
        this.shell = shell;
        this.logger = logger;
        ActiveGroup = new TabGroup();
        Layout = new GroupLayout(ActiveGroup);
        recentGroups.Add(ActiveGroup);
        window.Activated += OnWindowActivated;
        window.Deactivated += OnWindowDeactivated;
        window.Closed += Dispose;
        window.ConfirmClose = ConfirmCloseAsync;
        drops.Dropped += OnFilesDropped;
    }

    // The groups, the tabs, the active tab, or anything a tab shows (title, unsaved state, settings) changed.
    public event Action? Changed;

    public GroupLayout Layout { get; }

    public IReadOnlyList<TabGroup> Groups => Layout.Groups;

    public TabGroup ActiveGroup { get; private set; }

    public IEnumerable<Tab> AllTabs => Groups.SelectMany(group => group.Tabs);

    public Tab? ActiveTab => ActiveGroup.Active;

    public NoteDocument? ActiveNote => ActiveTab?.Document;

    public IReadOnlyList<string> RecentFiles => userData.State.GetList(UserData.RecentFilesKey);

    public bool CanReopenClosedTab => closed.Count > 0;

    // What tells a note tab apart from others in the window with the same title, or null (see TitleDetails).
    public string? TitleDetail(Tab tab) =>
        tab is { IsNote: true, Document.NotePath: { } path } &&
        TitleDetails.For(AllTabs.Where(other => other.IsNote).Select(other => (other.Title, other.Document!.NotePath))).TryGetValue(path, out var detail)
            ? detail
            : null;

    // Inserts text at the last drop point in a tab's editor; set by the UI for each note tab.
    public Func<Tab, string, Task>? InsertAtDrop { get; set; }

    // Opens the first tabs, once: the tab moved here from another window, the window's tabs from the session, or a
    // new-tab page. In the app's first window, if the app didn't close normally, the recovery tab lists the copies
    // left behind instead.
    public async Task StartAsync(Func<Func<Task>, Task> dispatcher, MovedTab? movedTab = null, SavedWindow? restored = null)
    {
        if (isStarted)
        {
            return;
        }

        isStarted = true;
        dispatch = dispatcher;
        var isFirstWindow = windows.Add(this);
        if (movedTab is not null)
        {
            AddMoved(movedTab);
            return;
        }

        if (isFirstWindow)
        {
            foreach (var problem in userData.Problems)
            {
                logger.LogWarning("{Problem}", problem);
            }
        }

        if (restored is not null)
        {
            await RestoreAsync(restored);
            return;
        }

        if (!isFirstWindow)
        {
            NewTab();
            return;
        }

        if (!await ListRecoveryCopiesAsync() || !DiscardUneditedCopies())
        {
            NewTab();
            return;
        }

        Add(new Tab(TabKind.Recovery, null), ActiveGroup, after: null);
    }

    public void NewWindow() => opener.OpenWindow();

    // A window's only tab stays, and neither Project Settings, which belongs to the note it was opened from in this
    // window, nor the recovery tab can move.
    public bool CanMoveToNewWindow(Tab tab) => !IsOneOfAKind(tab) && AllTabs.Skip(1).Any();

    // The tab leaves this window and opens in a new one, where it starts at the given placement. Its note stays
    // open throughout: the new window's tab takes over a hold made here.
    public void MoveToNewWindow(Tab tab, TabPlacement? placement)
    {
        if (!CanMoveToNewWindow(tab) || FindGroup(tab) is null)
        {
            return;
        }

        var note = tab is { IsNote: true, Document: { } document } ? notes.Hold(document) : null;
        Remove(tab, rememberClosed: false);
        opener.OpenWindow(new MovedTab(tab.Kind, note, tab.IsPinned, placement));
    }

    // After the given tab in its group, or after the active tab.
    public void NewTab(Tab? after = null)
    {
        var group = FindGroup(after) ?? ActiveGroup;
        Add(new Tab(TabKind.NewTab, null), group, after ?? group.Active);
    }

    // At the end of a group's strip, as when its empty space is double-clicked.
    public void NewTabAtEnd(TabGroup group) => Add(new Tab(TabKind.NewTab, null), group, after: null);

    public TabGroup GroupOf(Tab tab) => Groups.First(group => group.Contains(tab));

    // Null for a tab that has closed since it was asked about, such as the tab a link was followed from.
    private TabGroup? FindGroup(Tab? tab) => tab is null ? null : Groups.FirstOrDefault(group => group.Contains(tab));

    // In place of a new-tab page (the one given, or the active one), otherwise in a new tab.
    public void NewNote(Tab? page = null)
    {
        var group = FindGroup(page) ?? ActiveGroup;
        Show(notes.CreateUntitled(dialogs, dispatch), page, group.Active, group);
    }

    public async Task OpenFileAsync(Tab? page = null)
    {
        if (await fileDialogs.PickFileToOpenAsync() is { } path)
        {
            await OpenAsync(path, page);
        }
    }

    public async Task OpenRecentFileAsync(string path, Tab? page = null)
    {
        if (!File.Exists(path))
        {
            await RemoveRecentFileAsync(path);
            await dialogs.ShowAsync(FileDialogs.Message("File Not Found", $"\"{path}\" no longer exists, so it will be removed from the recent files."));
            return;
        }

        await OpenAsync(path, page);
    }

    // Opening the file again adds it back, as it does any file.
    public Task RemoveRecentFileAsync(string path) => SetRecentFilesAsync(RecentItems.Remove(RecentFiles, path));

    public Task ClearRecentFilesAsync() => SetRecentFilesAsync([]);

    private async Task SetRecentFilesAsync(IReadOnlyList<string> recentFiles)
    {
        userData.State.SetList(UserData.RecentFilesKey, recentFiles);
        Changed?.Invoke();
        await UserFiles.SaveAsync(userData.State, dialogs, logger);
    }

    // Shows a note: switches to its tab if the group shows it already, otherwise opens it in a tab after `beside`
    // (or the active tab) in that tab's group, or in place of a new-tab page. A note open only in another group gets
    // another tab here, sharing the note. False if it couldn't be read.
    public async Task<bool> OpenAsync(string path, Tab? page = null, Tab? beside = null)
    {
        var group = FindGroup(beside) ?? FindGroup(page) ?? ActiveGroup;
        if (NoteTab(group, path) is { } shown)
        {
            shown.IsSoft = false;
            Activate(shown);
            return true;
        }

        if (await notes.OpenAsync(path, dialogs, dispatch) is not { } note)
        {
            return false;
        }

        Show(note, page, beside ?? group.Active, group);
        return true;
    }

    // A single click in the explorer: the note opens in the active group's soft-opened tab, which takes the place of
    // the one there or of a new-tab page, or comes after the active tab. A tab already showing the note is just
    // switched to. Either way the explorer keeps focus. False if it couldn't be read.
    public async Task<bool> OpenSoftAsync(string path)
    {
        var group = ActiveGroup;
        if (NoteTab(group, path) is { } shown)
        {
            shown.LeavesFocus = shown != ActiveTab;
            Activate(shown);
            return true;
        }

        if (await notes.OpenAsync(path, dialogs, dispatch) is not { } note)
        {
            return false;
        }

        var tab = new Tab(TabKind.Note, note) { IsSoft = true, LeavesFocus = true };
        var replaced = group.Tabs.FirstOrDefault(other => other.IsSoft) ?? (group.Active is { Kind: TabKind.NewTab } page ? page : null);
        Watch(tab);
        if (replaced is null)
        {
            group.Insert(tab, group.Active);
            Activate(tab);
            return true;
        }

        group.Replace(replaced, tab);
        Release(replaced);
        Activate(tab);
        return true;
    }

    // Double-clicking a soft-opened tab, or its file in the explorer, keeps it.
    public void Keep(Tab tab)
    {
        if (!tab.IsSoft)
        {
            return;
        }

        tab.IsSoft = false;
        Changed?.Invoke();
    }

    private static Tab? NoteTab(TabGroup group, string path) =>
        group.Tabs.FirstOrDefault(tab => tab.IsNote && tab.Document!.NotePath is { } open && RecentItems.SamePath(open, path));

    // Opens or switches to the Project Settings tab for the project of a note tab, after it in its group. A project has
    // one Project Settings tab in the window.
    public async Task ShowProjectSettingsAsync(Tab from)
    {
        if (from.Document?.ProjectRoot is { } root)
        {
            await ShowProjectSettingsAsync(root, GroupOf(from), from);
        }
    }

    // The same for a project's folder, as when its project file is opened in the explorer: after the active tab.
    public Task ShowProjectSettingsAsync(string root) => ShowProjectSettingsAsync(root, ActiveGroup, ActiveTab);

    // The tab holds its own document for the project (NoteDocument.ShowProjectSettingsAsync), so it stays open when the
    // notes it was opened from close.
    private async Task ShowProjectSettingsAsync(string root, TabGroup group, Tab? after)
    {
        var existing = AllTabs.FirstOrDefault(tab => tab.Kind == TabKind.ProjectSettings && tab.Document!.ProjectRoot is { } open && ProjectPaths.Same(open, root));
        if (existing is not null)
        {
            Activate(existing);
            return;
        }

        Add(new Tab(TabKind.ProjectSettings, await ProjectSettingsDocumentAsync(root)), group, after);
    }

    private async Task<NoteDocument> ProjectSettingsDocumentAsync(string root)
    {
        var document = notes.CreateUntitled(dialogs, dispatch);
        await document.ShowProjectSettingsAsync(root);
        return document;
    }

    public void Activate(Tab tab) => Activate(tab, remember: true);

    // Focuses a group's active tab: Ctrl + 1 to 8 count the groups from 0 here.
    public void FocusGroup(int index)
    {
        if (index >= 0 && index < Groups.Count && Groups[index].Active is { } tab)
        {
            Activate(tab);
        }
    }

    // Ctrl + K, then an arrow.
    public void FocusNeighbor(SplitSide side)
    {
        if (Layout.Neighbor(ActiveGroup, side)?.Active is { } tab)
        {
            Activate(tab);
        }
    }

    // Ctrl + Tab: steps through tabs in recently used order, without changing that order until the choice is
    // made (EndCycle, when Ctrl is released).
    public void CycleRecent(bool forward)
    {
        var recent = ActiveGroup.Recent;
        if (recent.Count < 2)
        {
            return;
        }

        cycleStep = ((forward ? cycleStep + 1 : cycleStep - 1) % recent.Count + recent.Count) % recent.Count;
        Activate(recent[cycleStep], remember: false);
    }

    public void EndCycle()
    {
        if (cycleStep != 0 && ActiveTab is { } chosen)
        {
            Activate(chosen, remember: true);
        }

        cycleStep = 0;
    }

    // Ctrl + Page Up / Page Down: the previous or next tab in the active group's strip, wrapping around.
    public void ActivateNeighbor(bool next)
    {
        var tabs = ActiveGroup.Tabs;
        if (ActiveTab is not { } active || tabs.Count < 2)
        {
            return;
        }

        var index = (ActiveGroup.IndexOf(active) + (next ? 1 : tabs.Count - 1)) % tabs.Count;
        Activate(tabs[index]);
    }

    public void Move(Tab tab, int index)
    {
        GroupOf(tab).Move(tab, index);
        Changed?.Invoke();
    }

    // Moves a tab into a group's strip at a position (negative for the end), and shows it there. The group it
    // leaves closes if that was its last tab.
    public void MoveToGroup(Tab tab, TabGroup target, int index)
    {
        var source = GroupOf(tab);
        if (source == target)
        {
            Move(tab, index);
            Activate(tab);
            return;
        }

        source.Remove(tab);
        target.InsertAt(tab, index);
        Activate(tab);
        CloseGroupIfEmpty(source);
    }

    // Moves a tab into a new group on one side of a group, as when it's dropped on that edge.
    public void MoveToNewGroup(Tab tab, TabGroup beside, SplitSide side)
    {
        var source = GroupOf(tab);
        if (source == beside && source.Tabs.Count == 1)
        {
            return;
        }

        var added = new TabGroup();
        Layout.Split(beside, added, side);
        source.Remove(tab);
        added.InsertAt(tab, -1);
        Activate(tab);
        CloseGroupIfEmpty(source);
    }

    public void SetPinned(Tab tab, bool isPinned)
    {
        tab.IsSoft &= !isPinned;
        GroupOf(tab).SetPinned(tab, isPinned);
        Changed?.Invoke();
    }

    // Another tab on the same note, just after it.
    public void Duplicate(Tab tab)
    {
        if (tab.Document is { } note && tab.IsNote)
        {
            Add(new Tab(TabKind.Note, notes.Hold(note)), GroupOf(tab), tab);
        }
    }

    // Project Settings is one tab per project, and the recovery tab one per app, so they can't be split.
    public static bool CanSplit(Tab tab) => !IsOneOfAKind(tab);

    private static bool IsOneOfAKind(Tab tab) => tab.Kind is TabKind.ProjectSettings or TabKind.Recovery;

    // Opens the tab again in a new group on that side: another tab on the same note, or another new-tab page.
    public void Split(Tab tab, SplitSide side)
    {
        if (!CanSplit(tab))
        {
            return;
        }

        var copy = tab.IsNote ? new Tab(TabKind.Note, notes.Hold(tab.Document!)) : new Tab(TabKind.NewTab, null);
        var added = new TabGroup();
        Layout.Split(GroupOf(tab), added, side);
        Add(copy, added, after: null);
    }

    public void MoveDivider(LayoutSplit split, int index, double position, double minimumSize)
    {
        Layout.MoveDivider(split, index, position, minimumSize);
        Changed?.Invoke();
    }

    public void EvenOut(LayoutSplit split, int index)
    {
        Layout.EvenOut(split, index);
        Changed?.Invoke();
    }

    // Closes one tab, asking about unsaved changes if it's the note's last tab anywhere, or about the copies the
    // recovery tab still lists. False if canceled.
    public async Task<bool> CloseAsync(Tab tab)
    {
        if (await AskAboutUnrestoredCopiesAsync([tab]) is not { } unrestored)
        {
            return false;
        }

        if (IsLastHolder(tab) && tab.Document is { IsDirty: true } note)
        {
            note.UseWindow(dialogs, dispatch);
            if (!await note.ConfirmDiscardAsync())
            {
                return false;
            }
        }

        await SettleUnrestoredCopiesAsync([tab], unrestored);
        Remove(tab);
        return true;
    }

    // Closes several tabs at once, asking once about every note that would close with unsaved changes, and about
    // the recovery tab's copies. False if canceled, or if a note couldn't be saved; then nothing closes.
    public async Task<bool> CloseAsync(IReadOnlyList<Tab> tabs)
    {
        if (await AskAboutUnrestoredCopiesAsync(tabs) is not { } unrestored || !await ConfirmClosingAsync(tabs))
        {
            return false;
        }

        await SettleUnrestoredCopiesAsync(tabs, unrestored);
        foreach (var tab in tabs.Where(tab => FindGroup(tab) is not null))
        {
            Remove(tab);
        }

        return true;
    }

    // These close tabs in the given tab's group.
    public Task<bool> CloseAllAsync(Tab of) => CloseAsync(GroupOf(of).Tabs.ToList());

    public Task<bool> CloseOthersAsync(Tab keep) => CloseAsync(GroupOf(keep).Tabs.Where(tab => tab != keep).ToList());

    public Task<bool> CloseToTheLeftAsync(Tab of) => CloseAsync(GroupOf(of).Tabs.Take(GroupOf(of).IndexOf(of)).ToList());

    public Task<bool> CloseToTheRightAsync(Tab of) => CloseAsync(GroupOf(of).Tabs.Skip(GroupOf(of).IndexOf(of) + 1).ToList());

    public Task<bool> CloseUnpinnedAsync(Tab of) => CloseAsync(GroupOf(of).Tabs.Where(tab => !tab.IsPinned).ToList());

    // Reopens the most recently closed tab whose note still exists.
    public async Task ReopenClosedTabAsync()
    {
        while (closed.TryPop(out var tab))
        {
            if (tab.Kind == TabKind.ProjectSettings && projects.RootFor(tab.Path) is { } root)
            {
                await ShowProjectSettingsAsync(root);
                return;
            }

            if (tab.Kind == TabKind.Note && File.Exists(tab.Path) && await OpenAsync(tab.Path))
            {
                return;
            }
        }
    }

    // Saves every note with unsaved changes that this window shows. False if one wasn't saved.
    public async Task<bool> SaveAllAsync()
    {
        foreach (var note in DirtyNotes(AllTabs))
        {
            note.UseWindow(dialogs, dispatch);
            if (!await note.SaveOrSaveAsAsync())
            {
                return false;
            }
        }

        return true;
    }

    // The program's Auto Save setting (settings.yaml, or the built-in default), which notes follow unless their
    // project sets its own.
    public bool ProgramAutoSave => UserData.ReadBool(userData.Settings, SettingDefinitions.AutoSave) ?? saving.AutoSave;

    // File > Auto Save changes the setting where the active note gets it: its project's value when the project sets
    // one (kept in the project even when it matches the program setting), otherwise the program setting, which
    // every open note may follow.
    public async Task ToggleAutoSaveAsync()
    {
        if (ActiveNote is { AutoSaveSetByProject: true } active)
        {
            var projectSettings = new ProjectSettingsEditor(active, dialogs, notes, logger);
            await projectSettings.SetInProjectAsync(SettingDefinitions.AutoSave, active.Settings.AutoSave ? "false" : "true");
            return;
        }

        UserData.WriteBool(userData.Settings, SettingDefinitions.AutoSave, !ProgramAutoSave);
        await UserFiles.SaveAsync(userData.Settings, dialogs, logger);
        foreach (var note in notes.All)
        {
            note.ApplySettings();
        }
    }

    // Asks about every note this window would close with unsaved changes; a note another window also shows stays
    // open there, so it isn't asked about. True means go ahead. Closing the last window ends the session, which keeps
    // it for the next launch; closing any other window drops it from the session.
    public async Task<bool> ConfirmCloseAsync()
    {
        if (!await ConfirmClosingAsync(AllTabs.ToList()))
        {
            return false;
        }

        if (windows.All.All(open => open == this))
        {
            await recorder.EndAsync();
        }

        return true;
    }

    // Asks, in this window, about every note any window would close with unsaved changes, as Exit closes them all,
    // then ends the session.
    public async Task<bool> ConfirmExitAsync()
    {
        if (!await ConfirmClosingAsync(windows.AllTabs.Concat(AllTabs).Distinct().ToList()))
        {
            return false;
        }

        await recorder.EndAsync();
        return true;
    }

    // The copies the recovery tab lists, newest first.
    public IReadOnlyList<RecoveryCopy> RecoveryCopies => notes.Recovery.Copies;

    // The title a copy is listed under: its note's title, by the program's settings.
    public string RecoveryCopyTitle(RecoveryCopy copy) =>
        NoteTitle.For(copy.Text, copy.Key.NotePath, NoteSettings.Resolve(new SettingDefinitions(saving), userData.Settings, project: null).LowestTitleHeadingLevel);

    // Opens a listed copy in a tab after the recovery tab, which closes once nothing is left in it.
    public async Task RestoreAsync(RecoveryCopy copy, Tab recoveryTab)
    {
        await RestoreIntoTabAsync(copy, GroupOf(recoveryTab), recoveryTab);
        CloseRecoveryTabIfEmpty(recoveryTab);
    }

    // Opens every listed copy, in list order, after the recovery tab.
    public async Task RestoreAllAsync(Tab recoveryTab)
    {
        var group = GroupOf(recoveryTab);
        var after = recoveryTab;
        foreach (var copy in RecoveryCopies.ToList())
        {
            after = await RestoreIntoTabAsync(copy, group, after) ?? after;
        }

        CloseRecoveryTabIfEmpty(recoveryTab);
    }

    // Deletes a listed copy without asking, as removing a recent file does.
    public async Task DiscardAsync(RecoveryCopy copy, Tab recoveryTab)
    {
        await TryDiscardAsync(copy);
        Changed?.Invoke();
        CloseRecoveryTabIfEmpty(recoveryTab);
    }

    // When the window closes, or its services end. A note this window shared with another window moves to that
    // window, so its dialogs and file watching don't go to a window that's gone.
    public void Dispose()
    {
        if (isDisposed)
        {
            return;
        }

        isDisposed = true;
        window.Closed -= Dispose;
        window.Activated -= OnWindowActivated;
        window.Deactivated -= OnWindowDeactivated;
        window.ConfirmClose = null;
        drops.Dropped -= OnFilesDropped;
        windows.Remove(this);
        foreach (var tab in AllTabs.ToList())
        {
            Release(tab);
            if (tab.Document is { } note && notes.HolderCount(note) > 0)
            {
                windows.All.FirstOrDefault(other => other.Shows(note))?.TakeOver(note);
            }
        }

        // Notes another window still shows lose this window's project.
        if (ProjectRoot is not null)
        {
            LetGoOfProject();
            _ = notes.RefreshProjectsAsync();
        }
    }

    private bool Shows(NoteDocument note) => AllTabs.Any(tab => tab.IsNote && tab.Document == note);

    private void TakeOver(NoteDocument note) => note.UseWindow(dialogs, dispatch);

    // False if no copies were found, or they couldn't be read.
    private async Task<bool> ListRecoveryCopiesAsync()
    {
        try
        {
            await notes.Recovery.LoadAsync();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            logger.LogError(exception, "Couldn't read the recovery copies.");
            return false;
        }

        return RecoveryCopies.Count > 0;
    }

    // False if no copies are left.
    private bool DiscardUneditedCopies()
    {
        try
        {
            notes.Recovery.DiscardUnedited();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            logger.LogError(exception, "Couldn't delete a recovery copy.");
        }

        return RecoveryCopies.Count > 0;
    }

    // Null if the copy is no longer listed, or its file couldn't be read.
    private async Task<Tab?> RestoreIntoTabAsync(RecoveryCopy copy, TabGroup group, Tab after)
    {
        if (!notes.Recovery.Contains(copy) || await RestoreCopyAsync(copy, reportError: true) is not { } note)
        {
            return null;
        }

        var tab = new Tab(TabKind.Note, note);
        Add(tab, group, after);
        return tab;
    }

    // A listed copy as an open note, held once, and no longer listed. A copy of a file that's already open is
    // restored as an untitled note, so neither writes over the other. Null if its file couldn't be read.
    private async Task<NoteDocument?> RestoreCopyAsync(RecoveryCopy copy, bool reportError)
    {
        var isOpen = copy.Key.NotePath is { } path && notes.Find(path) is not null;
        var note = notes.CreateUntitled(dialogs, dispatch);
        try
        {
            await note.RestoreAsync(isOpen ? copy with { Key = copy.Key with { NotePath = null } } : copy);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            notes.Release(note);
            logger.LogError(exception, "Couldn't restore a recovery copy.");
            if (reportError)
            {
                await dialogs.ShowAsync(FileDialogs.Message("Couldn't Restore", $"\"{copy.Key.NotePath}\" couldn't be read: {exception.Message}"));
            }

            return null;
        }

        notes.Recovery.Take(copy);
        return note;
    }

    private void CloseRecoveryTabIfEmpty(Tab recoveryTab)
    {
        if (RecoveryCopies.Count == 0 && FindGroup(recoveryTab) is not null)
        {
            Remove(recoveryTab);
        }
    }

    // A copy whose files couldn't be deleted stays listed.
    private async Task TryDiscardAsync(RecoveryCopy copy)
    {
        try
        {
            notes.Recovery.Discard(copy);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            logger.LogError(exception, "Couldn't delete a recovery copy.");
            await dialogs.ShowAsync(FileDialogs.Message("Couldn't Discard", $"The recovery copy couldn't be deleted: {exception.Message}"));
        }
    }

    // Asked when the recovery tab closes while it lists copies; null if canceled. Keep is the answer when there's
    // nothing to ask.
    private async Task<UnrestoredCopiesAnswer?> AskAboutUnrestoredCopiesAsync(IReadOnlyList<Tab> tabs)
    {
        if (RecoveryCopies.Count == 0 || !ClosesRecoveryTab(tabs))
        {
            return UnrestoredCopiesAnswer.Keep;
        }

        return FileDialogs.ToUnrestoredCopies(await dialogs.ShowAsync(FileDialogs.UnrestoredCopies()));
    }

    // Kept copies, and any that couldn't be deleted, stay on disk and are listed at the next start.
    private async Task SettleUnrestoredCopiesAsync(IReadOnlyList<Tab> tabs, UnrestoredCopiesAnswer answer)
    {
        if (!ClosesRecoveryTab(tabs))
        {
            return;
        }

        if (answer == UnrestoredCopiesAnswer.Delete)
        {
            foreach (var copy in RecoveryCopies.ToList())
            {
                await TryDiscardAsync(copy);
            }
        }

        notes.Recovery.Keep();
    }

    private static bool ClosesRecoveryTab(IReadOnlyList<Tab> tabs) => tabs.Any(tab => tab.Kind == TabKind.Recovery);

    private async Task<bool> ConfirmClosingAsync(IReadOnlyList<Tab> tabs)
    {
        var closing = DirtyNotes(tabs.Where(tab => tab.IsNote && NoteTabsAmong(tab.Document!, tabs) == notes.HolderCount(tab.Document!))).ToList();
        if (closing.Count == 0)
        {
            return true;
        }

        switch (FileDialogs.ToUnsavedChanges(await dialogs.ShowAsync(FileDialogs.UnsavedNotes(closing.Select(note => note.Title).ToList()))))
        {
            case UnsavedChangesAnswer.Save:
                foreach (var note in closing)
                {
                    note.UseWindow(dialogs, dispatch);
                    if (!await note.SaveOrSaveAsAsync())
                    {
                        return false;
                    }
                }

                return true;
            case UnsavedChangesAnswer.DontSave:
                foreach (var note in closing)
                {
                    note.DiscardChanges();
                }

                return true;
            default:
                return false;
        }
    }

    // The notes with unsaved changes shown in these tabs, once each.
    private static IEnumerable<NoteDocument> DirtyNotes(IEnumerable<Tab> tabs) =>
        tabs.Where(tab => tab.IsDirty).Select(tab => tab.Document!).Distinct();

    private static int NoteTabsAmong(NoteDocument note, IEnumerable<Tab> tabs) =>
        tabs.Count(tab => tab.IsNote && tab.Document == note);

    private bool IsLastHolder(Tab tab) => tab.IsNote && notes.HolderCount(tab.Document!) == 1;

    // A note opened while a new-tab page is showing takes the page's place, as in a browser.
    private void Show(NoteDocument note, Tab? page, Tab? after, TabGroup group)
    {
        page ??= group.Active is { Kind: TabKind.NewTab } active ? active : null;
        var tab = new Tab(TabKind.Note, note);
        if (page is { Kind: TabKind.NewTab } && group.Contains(page))
        {
            Watch(tab);
            group.Replace(page, tab);
            Activate(tab);
            return;
        }

        Add(tab, group, after);
    }

    private void Add(Tab tab, TabGroup group, Tab? after)
    {
        Watch(tab);
        group.Insert(tab, after is not null && group.Contains(after) ? after : null);
        Activate(tab);
    }

    private void Activate(Tab tab, bool remember)
    {
        var previous = ActiveTab;
        var group = GroupOf(tab);
        ActiveGroup = group;
        recentGroups.Remove(group);
        recentGroups.Insert(0, group);
        group.Activate(tab, remember);
        if (previous?.Document is { } left && left != tab.Document && previous.IsNote)
        {
            dispatch(left.SaveOnTabSwitchAsync);
        }

        if (tab.Document is { } shown)
        {
            shown.UseWindow(dialogs, dispatch);
        }

        UpdateWindowTitle();
        Changed?.Invoke();
    }

    // A moved tab isn't remembered for Reopen Closed Tab, since it's still open.
    private void Remove(Tab tab, bool rememberClosed = true)
    {
        if (rememberClosed && tab.Document?.NotePath is { } path && tab.Kind != TabKind.NewTab)
        {
            closed.Push(new ClosedTab(tab.Kind, path));
        }

        var group = GroupOf(tab);
        group.Remove(tab);
        Release(tab);
        CloseGroupIfEmpty(group);
        if (ActiveGroup.Active is { } next)
        {
            Activate(next, remember: true);
        }
    }

    // An empty group closes, and the most recently used group left becomes active. The last group stays, showing a
    // new-tab page.
    private void CloseGroupIfEmpty(TabGroup group)
    {
        if (group.Tabs.Count > 0)
        {
            return;
        }

        if (Groups.Count == 1)
        {
            Add(new Tab(TabKind.NewTab, null), group, after: null);
            return;
        }

        Layout.Remove(group);
        recentGroups.Remove(group);
        if (ActiveGroup == group)
        {
            ActiveGroup = recentGroups.FirstOrDefault(Groups.Contains) ?? Groups[0];
            if (ActiveGroup.Active is { } shown)
            {
                Activate(shown, remember: true);
            }
        }

        Changed?.Invoke();
    }

    // Note tabs hold their notes open, and Project Settings tabs their own documents (Tab.HoldsDocument).
    private void Watch(Tab tab)
    {
        if (tab is { HoldsDocument: true, Document: { } note })
        {
            note.Changed += OnNoteChanged;
        }
    }

    private void Release(Tab tab)
    {
        if (tab is { HoldsDocument: true, Document: { } note })
        {
            note.Changed -= OnNoteChanged;
            notes.Release(note);
        }
    }

    // Editing a note keeps its soft-opened tabs.
    private void OnNoteChanged()
    {
        foreach (var tab in AllTabs.Where(tab => tab.IsSoft && tab.IsDirty))
        {
            tab.IsSoft = false;
        }

        UpdateWindowTitle();
        Changed?.Invoke();
    }

    private void UpdateWindowTitle()
    {
        var tab = ActiveTab;
        window.SetTitle((tab?.IsDirty == true ? UnsavedMarker : "") + (tab?.Title ?? Tab.NewTabTitle) + WindowTitleSuffix);
    }

    // Recent files and the program's settings are shared by every window and may have changed in another one.
    private void OnWindowActivated() => Changed?.Invoke();

    // A tab moved from another window keeps its pin and placement, and its note's hold.
    private void AddMoved(MovedTab movedTab)
    {
        var tab = new Tab(movedTab.Kind, movedTab.Document) { StartPlacement = movedTab.Placement };
        if (movedTab.Document is { } note)
        {
            note.UseWindow(dialogs, dispatch);
        }

        Add(tab, ActiveGroup, after: null);
        if (movedTab.IsPinned)
        {
            SetPinned(tab, true);
        }
    }

    private void OnWindowDeactivated() => dispatch(async () =>
    {
        foreach (var note in AllTabs.Where(tab => tab.IsNote).Select(tab => tab.Document!).Distinct().ToList())
        {
            await note.SaveOnFocusLossAsync();
        }
    });

    private void OnFilesDropped(IReadOnlyList<string> paths) => dispatch(() => InsertLinksAsync(paths));

    private async Task InsertLinksAsync(IReadOnlyList<string> paths)
    {
        if (ActiveTab is not { IsNote: true } tab || InsertAtDrop is null || paths.Count == 0 || !await tab.Document!.EnsureSavedAsync(DropSaveFirstReason))
        {
            return;
        }

        await InsertAtDrop(tab, DroppedFileLinks.ForAll(tab.Document.NotePath!, paths));
    }

    private sealed record ClosedTab(TabKind Kind, string Path);
}
