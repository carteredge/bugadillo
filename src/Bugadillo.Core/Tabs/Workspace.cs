using Bugadillo.Core.Dialogs;
using Bugadillo.Core.Documents;
using Bugadillo.Core.Files;
using Bugadillo.Core.Hosting;
using Bugadillo.Core.Settings;
using Microsoft.Extensions.Logging;

namespace Bugadillo.Core.Tabs;

// A window's tabs: opening, closing, switching, pinning, and duplicating them, and the window-wide file commands
// (Save All, the unsaved-changes check on closing, dropped files, saving when the window loses focus). The notes
// themselves are shared through OpenNotes, so a note open in two tabs is one document.
public sealed class Workspace : IDisposable
{
    private const string WindowTitleSuffix = " — Bugadillo";
    private const string UnsavedMarker = "● ";
    private const string DropSaveFirstReason = "Links to dropped files are relative to the note's folder.";

    private readonly DialogService dialogs;
    private readonly ISystemFileDialogs fileDialogs;
    private readonly IWindowHost window;
    private readonly IFileDrops drops;
    private readonly OpenNotes notes;
    private readonly UserData userData;
    private readonly SavingSettings saving;
    private readonly ILogger<Workspace> logger;
    private readonly Stack<ClosedTab> closed = new();
    private Func<Func<Task>, Task> dispatch = work => work();
    private int cycleStep;
    private bool isStarted;

    public Workspace(
        DialogService dialogs,
        ISystemFileDialogs fileDialogs,
        IWindowHost window,
        IFileDrops drops,
        OpenNotes notes,
        UserData userData,
        SavingSettings saving,
        ILogger<Workspace> logger)
    {
        this.dialogs = dialogs;
        this.fileDialogs = fileDialogs;
        this.window = window;
        this.drops = drops;
        this.notes = notes;
        this.userData = userData;
        this.saving = saving;
        this.logger = logger;
        window.Deactivated += OnWindowDeactivated;
        window.ConfirmClose = ConfirmCloseAsync;
        drops.Dropped += OnFilesDropped;
    }

    // The tabs, the active tab, or anything a tab shows (title, unsaved state, settings) changed.
    public event Action? Changed;

    public TabGroup Group { get; } = new();

    public Tab? ActiveTab => Group.Active;

    public NoteDocument? ActiveNote => ActiveTab?.Document;

    public IReadOnlyList<string> RecentFiles => userData.State.GetList(UserData.RecentFilesKey);

    public bool CanReopenClosedTab => closed.Count > 0;

    // Inserts text at the last drop point in a tab's editor; set by the UI for each note tab.
    public Func<Tab, string, Task>? InsertAtDrop { get; set; }

    // Opens the first tab, once. If the app didn't close normally, the newest recovery copy is offered in it.
    public async Task StartAsync(Func<Func<Task>, Task> dispatcher)
    {
        if (isStarted)
        {
            return;
        }

        isStarted = true;
        dispatch = dispatcher;
        foreach (var problem in userData.Problems)
        {
            logger.LogWarning("{Problem}", problem);
        }

        if (!await OfferRecoveryAsync())
        {
            NewTab();
        }
    }

    // After the active tab, or last, as when the strip's empty space is double-clicked.
    public void NewTab(bool atEnd = false) => Add(new Tab(TabKind.NewTab, null), atEnd ? null : ActiveTab);

    // In place of a new-tab page (the one given, or the active one), otherwise in a new tab.
    public void NewNote(Tab? page = null) => Show(notes.CreateUntitled(dialogs, dispatch), page, ActiveTab);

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

    // Shows a note: switches to its tab if this window shows it already, otherwise opens it in a tab after
    // `beside` (or the active tab), or in place of a new-tab page. False if it couldn't be read.
    public async Task<bool> OpenAsync(string path, Tab? page = null, Tab? beside = null)
    {
        if (Group.Tabs.FirstOrDefault(tab => tab.IsNote && tab.Document!.NotePath is { } open && RecentItems.SamePath(open, path)) is { } shown)
        {
            Activate(shown);
            return true;
        }

        if (await notes.OpenAsync(path, dialogs, dispatch) is not { } note)
        {
            return false;
        }

        Show(note, page, beside ?? ActiveTab);
        return true;
    }

    // Opens or switches to the Project Settings tab for the project of a note tab.
    public void ShowProjectSettings(Tab from)
    {
        if (from.Document is not { } note)
        {
            return;
        }

        var existing = Group.Tabs.FirstOrDefault(tab => tab.Kind == TabKind.ProjectSettings && tab.Document!.SharesProjectWith(note));
        if (existing is not null)
        {
            Activate(existing);
            return;
        }

        Add(new Tab(TabKind.ProjectSettings, note), from);
    }

    public void Activate(Tab tab) => Activate(tab, remember: true);

    // Ctrl + Tab: steps through tabs in recently used order, without changing that order until the choice is
    // made (EndCycle, when Ctrl is released).
    public void CycleRecent(bool forward)
    {
        if (Group.Recent.Count < 2)
        {
            return;
        }

        cycleStep = ((forward ? cycleStep + 1 : cycleStep - 1) % Group.Recent.Count + Group.Recent.Count) % Group.Recent.Count;
        Activate(Group.Recent[cycleStep], remember: false);
    }

    public void EndCycle()
    {
        if (cycleStep != 0 && ActiveTab is { } chosen)
        {
            Activate(chosen, remember: true);
        }

        cycleStep = 0;
    }

    // Ctrl + Page Up / Page Down: the previous or next tab in the strip, wrapping around.
    public void ActivateNeighbor(bool next)
    {
        if (ActiveTab is not { } active || Group.Tabs.Count < 2)
        {
            return;
        }

        var index = (Group.IndexOf(active) + (next ? 1 : Group.Tabs.Count - 1)) % Group.Tabs.Count;
        Activate(Group.Tabs[index]);
    }

    public void Move(Tab tab, int index)
    {
        Group.Move(tab, index);
        Changed?.Invoke();
    }

    public void SetPinned(Tab tab, bool isPinned)
    {
        Group.SetPinned(tab, isPinned);
        Changed?.Invoke();
    }

    // Another tab on the same note, just after it.
    public void Duplicate(Tab tab)
    {
        if (tab.Document is { } note && tab.IsNote)
        {
            Add(new Tab(TabKind.Note, notes.Hold(note)), tab);
        }
    }

    // Closes one tab, asking about unsaved changes if it's the note's last tab anywhere. False if cancelled.
    public async Task<bool> CloseAsync(Tab tab)
    {
        if (IsLastHolder(tab) && tab.Document is { IsDirty: true } note)
        {
            note.Dialogs = dialogs;
            if (!await note.ConfirmDiscardAsync())
            {
                return false;
            }
        }

        Remove(tab);
        return true;
    }

    // Closes several tabs at once, asking once about every note that would close with unsaved changes. False if
    // cancelled, or if a note couldn't be saved; then nothing closes.
    public async Task<bool> CloseAsync(IReadOnlyList<Tab> tabs)
    {
        if (!await ConfirmClosingAsync(tabs))
        {
            return false;
        }

        foreach (var tab in tabs)
        {
            Remove(tab);
        }

        return true;
    }

    public Task<bool> CloseAllAsync() => CloseAsync(Group.Tabs.ToList());

    public Task<bool> CloseOthersAsync(Tab keep) => CloseAsync(Group.Tabs.Where(tab => tab != keep).ToList());

    public Task<bool> CloseToTheLeftAsync(Tab of) => CloseAsync(Group.Tabs.Take(Group.IndexOf(of)).ToList());

    public Task<bool> CloseToTheRightAsync(Tab of) => CloseAsync(Group.Tabs.Skip(Group.IndexOf(of) + 1).ToList());

    public Task<bool> CloseUnpinnedAsync() => CloseAsync(Group.Tabs.Where(tab => !tab.IsPinned).ToList());

    // Reopens the most recently closed tab whose note still exists.
    public async Task ReopenClosedTabAsync()
    {
        while (closed.TryPop(out var tab))
        {
            if (!File.Exists(tab.Path) || !await OpenAsync(tab.Path))
            {
                continue;
            }

            if (tab.Kind == TabKind.ProjectSettings && ActiveTab is { } note)
            {
                ShowProjectSettings(note);
            }

            return;
        }
    }

    // Saves every note with unsaved changes that this window shows. False if one wasn't saved.
    public async Task<bool> SaveAllAsync()
    {
        foreach (var note in DirtyNotes(Group.Tabs))
        {
            note.Dialogs = dialogs;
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

    // Asks about every note this window would close with unsaved changes. True means go ahead.
    public Task<bool> ConfirmCloseAsync() => ConfirmClosingAsync(Group.Tabs.ToList());

    public void Dispose()
    {
        window.Deactivated -= OnWindowDeactivated;
        window.ConfirmClose = null;
        drops.Dropped -= OnFilesDropped;
        foreach (var tab in Group.Tabs.ToList())
        {
            Release(tab);
        }
    }

    private async Task<bool> OfferRecoveryAsync()
    {
        RecoveryCopy? copy;
        try
        {
            copy = await new RecoveryStore(userData.RecoveryFolder).NewestAsync();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            logger.LogError(exception, "Couldn't read the recovery copies.");
            return false;
        }

        if (copy is null)
        {
            return false;
        }

        var note = notes.CreateUntitled(dialogs, dispatch);
        var title = NoteTitle.For(copy.Text, copy.Key.NotePath, note.Settings.LowestTitleHeadingLevel);
        switch (FileDialogs.ToRestoreRecovery(await dialogs.ShowAsync(FileDialogs.RestoreRecovery(title, copy.SavedAt))))
        {
            case RecoveryAnswer.Restore:
                await note.RestoreAsync(copy);
                Show(note, page: null, after: null);
                return true;
            case RecoveryAnswer.Discard:
                new RecoveryStore(userData.RecoveryFolder).Delete(copy.Key);
                break;
        }

        notes.Release(note);
        return false;
    }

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
                    note.Dialogs = dialogs;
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
    private void Show(NoteDocument note, Tab? page, Tab? after)
    {
        page ??= ActiveTab is { Kind: TabKind.NewTab } active ? active : null;
        var tab = new Tab(TabKind.Note, note);
        if (page is { Kind: TabKind.NewTab } && Group.Contains(page))
        {
            Watch(tab);
            Group.Replace(page, tab);
            Activate(tab);
            return;
        }

        Add(tab, after);
    }

    private void Add(Tab tab, Tab? after)
    {
        Watch(tab);
        Group.Insert(tab, after);
        Activate(tab);
    }

    private void Activate(Tab tab, bool remember)
    {
        var previous = ActiveTab;
        Group.Activate(tab, remember);
        if (previous?.Document is { } left && left != tab.Document && previous.IsNote)
        {
            dispatch(left.SaveOnTabSwitchAsync);
        }

        if (tab.Document is { } shown)
        {
            shown.Dialogs = dialogs;
        }

        UpdateWindowTitle();
        Changed?.Invoke();
    }

    private void Remove(Tab tab)
    {
        if (tab.Document?.NotePath is { } path && tab.Kind != TabKind.NewTab)
        {
            closed.Push(new ClosedTab(tab.Kind, path));
        }

        Group.Remove(tab);
        Release(tab);
        if (tab is { IsNote: true, Document: { } note } && notes.HolderCount(note) == 0)
        {
            // Until projects can be opened, a Project Settings tab belongs to the note it was opened from.
            foreach (var settings in Group.Tabs.Where(other => other.Kind == TabKind.ProjectSettings && other.Document == note).ToList())
            {
                Group.Remove(settings);
            }
        }

        if (Group.Tabs.Count == 0)
        {
            NewTab();
            return;
        }

        if (Group.Active is { } next)
        {
            Activate(next, remember: true);
        }
    }

    // Only note tabs hold their note open; a Project Settings tab just refers to one.
    private void Watch(Tab tab)
    {
        if (tab is { IsNote: true, Document: { } note })
        {
            note.Changed += OnNoteChanged;
        }
    }

    private void Release(Tab tab)
    {
        if (tab is { IsNote: true, Document: { } note })
        {
            note.Changed -= OnNoteChanged;
            notes.Release(note);
        }
    }

    private void OnNoteChanged()
    {
        UpdateWindowTitle();
        Changed?.Invoke();
    }

    private void UpdateWindowTitle()
    {
        var tab = ActiveTab;
        window.SetTitle((tab?.IsDirty == true ? UnsavedMarker : "") + (tab?.Title ?? Tab.NewTabTitle) + WindowTitleSuffix);
    }

    private void OnWindowDeactivated() => dispatch(async () =>
    {
        foreach (var note in Group.Tabs.Where(tab => tab.IsNote).Select(tab => tab.Document!).Distinct().ToList())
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
