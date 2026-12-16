using Bugadillo.Core.Dialogs;
using Bugadillo.Core.Files;
using Bugadillo.Core.Hosting;
using Bugadillo.Core.Settings;
using Microsoft.Extensions.Logging;

namespace Bugadillo.Core.Documents;

// One open note: its text (shared by every tab showing it), its file, Auto Save, recovery copies, outside
// changes, and the settings that apply to it. Methods run on the UI's thread; the file watcher and timer reach it
// through the dispatcher of the window it was last used in, where its dialogs show too.
public sealed class NoteDocument : IDisposable
{
    public const string ProjectFileName = "project.bdproj";

    private readonly ISystemFileDialogs fileDialogs;
    private readonly IFileWatcher watcher;
    private readonly SettingDefinitions definitions;
    private readonly SavingSettings saving;
    private readonly UserData userData;
    private readonly RecoveryStore recovery;
    private readonly RecoveryList listedCopies;
    private readonly TimeProvider clock;
    private readonly ILogger logger;
    private Func<Func<Task>, Task> dispatch;
    private readonly ITimer dueTimer;

    private IDisposable? watch;
    private RecoveryKey recoveryKey = RecoveryKey.For(null);
    private bool savesOverListedCopy;
    private bool fileChangedAfterCopy;
    private TextFileContent? diskContent;
    private LineEnding? chosenLineEnding;
    private bool checkingDisk;
    private string titleText = "";
    private string? settingsNotePath;
    private bool hasSettingsBaseline;

    public NoteDocument(
        DialogService dialogs,
        ISystemFileDialogs fileDialogs,
        IFileWatcher watcher,
        SavingSettings saving,
        UserData userData,
        RecoveryList listedCopies,
        TimeProvider clock,
        ILogger logger,
        Func<Func<Task>, Task> dispatch)
    {
        Dialogs = dialogs;
        this.fileDialogs = fileDialogs;
        this.watcher = watcher;
        this.saving = saving;
        this.userData = userData;
        this.listedCopies = listedCopies;
        this.clock = clock;
        this.logger = logger;
        this.dispatch = dispatch;
        definitions = new SettingDefinitions(saving);
        recovery = new RecoveryStore(userData.RecoveryFolder);
        Settings = NoteSettings.Resolve(definitions, userData.Settings, project: null);
        Scheduler = new SaveScheduler(Settings.Delay, Settings.MaximumInterval);
        dueTimer = clock.CreateTimer(_ => this.dispatch(RunDueWorkAsync), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        Text = new SharedText("");
        Text.Edited += Edited;
    }

    // Title, unsaved state, read-only state, or settings changed.
    public event Action? Changed;

    // The text was replaced from a file: opened, restored, or reloaded after an outside change.
    public event Action? NoteLoaded;

    // The project or program setting for spellcheck changed while the note stayed open. Opening the note (and so
    // loading its project) doesn't count.
    public event Action? SpellcheckSettingChanged;

    // The window whose dialogs this note uses: the one it was last shown in.
    public DialogService Dialogs { get; private set; }

    // Dialogs, and the work its file watcher and timer start, go to this window from now on.
    public void UseWindow(DialogService dialogs, Func<Func<Task>, Task> windowDispatch)
    {
        Dialogs = dialogs;
        dispatch = windowDispatch;
    }

    public SharedText Text { get; }

    public string? NotePath { get; private set; }

    public string Title { get; private set; } = NoteTitle.Untitled;

    public bool IsDirty { get; private set; }

    // The ID of this opening's recovery copy, which the session records so a crash can bring the changes back.
    public string RecoveryId => recoveryKey.Id;

    public bool IsReadOnly { get; private set; }

    public YamlSettingsFile? Project { get; private set; }

    public NoteSettings Settings { get; private set; }

    public SettingDefinitions Definitions => definitions;

    public SaveScheduler Scheduler { get; }

    public bool AutoSaveSetByProject => Settings[SettingDefinitions.AutoSave].Source == SettingSource.Project;

    public IReadOnlyList<string> RecentFiles => userData.State.GetList(UserData.RecentFilesKey);

    public string? NoteFolder => NotePath is null ? null : Path.GetDirectoryName(Path.GetFullPath(NotePath));

    // Runs when Scheduler.DueAt passes: saves with Auto Save, otherwise writes a recovery copy. The title is
    // refreshed then too, so headings typed are picked up after a pause rather than on every keystroke.
    public async Task RunDueWorkAsync()
    {
        if (!Scheduler.IsDue(clock.GetUtcNow()))
        {
            ArmTimer();
            return;
        }

        Scheduler.Written();
        var text = Text.Text;
        UpdateTitle(text);
        if (!IsDirty)
        {
            DeleteRecoveryCopy(recoveryKey);
        }
        else if (CanAutoSave)
        {
            await SaveInPlaceAsync(text);
        }
        else if (Settings.RecoveryCopies)
        {
            await WriteRecoveryCopyAsync(text);
        }
    }

    // Reads a note from disk into this document. False if it couldn't be read. A note reopened from the session
    // doesn't change the recent files.
    public async Task<bool> OpenAsync(string path, bool rememberRecent = true)
    {
        TextFileContent content;
        try
        {
            content = await TextFile.ReadAsync(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            logger.LogError(exception, "Couldn't open {Path}.", path);
            await Dialogs.ShowAsync(FileDialogs.Message("Couldn't Open File", $"\"{path}\" couldn't be opened: {exception.Message}"));
            return false;
        }

        DeleteRecoveryCopy(recoveryKey);
        Text.Load(content.Text);
        ShowNote(path, content);
        await ReloadProjectAsync();
        if (rememberRecent)
        {
            await RememberRecentFilesAsync(RecentItems.Add(RecentFiles, path, saving.RecentItemLimit));
        }

        if (!content.IsValidUtf8)
        {
            await Dialogs.ShowAsync(FileDialogs.Message("Opened Read-Only",
                "This file isn't valid UTF-8, so some characters couldn't be read and are shown as �. To protect the original, Save is disabled; Save As still works."));
        }

        return true;
    }

    // Loads a recovery copy left by a crash. The note counts as unsaved unless the copy matches the file. If the file
    // was saved after the copy was written, the first save asks first.
    public async Task RestoreAsync(RecoveryCopy copy)
    {
        var path = copy.Key.NotePath;
        TextFileContent? content = null;
        if (path is not null && File.Exists(path))
        {
            content = await TextFile.ReadAsync(path);
        }

        Text.Load(copy.Text);
        ShowNote(path, content);
        recoveryKey = copy.Key;
        fileChangedAfterCopy = content is not null && File.GetLastWriteTimeUtc(path!) > copy.SavedAt.UtcDateTime;
        await ReloadProjectAsync();
        if (content is null)
        {
            Text.MarkUnsaved();
        }
        else
        {
            Text.MarkSaved(content.Text);
        }

        UpdateTitle(copy.Text);
        SetDirty(content?.Text != copy.Text);
    }

    // Read-only notes can't be saved over; Save As still works.
    public async Task<bool> SaveAsync()
    {
        if (IsReadOnly)
        {
            return false;
        }

        if (NotePath is null)
        {
            return await SaveAsAsync();
        }

        return await SaveInPlaceAsync(Text.Text);
    }

    public async Task<bool> SaveAsAsync()
    {
        var text = Text.Text;
        var suggestedName = NotePath is null ? FileNames.FromTitle(NoteTitle.For(text, null, Settings.LowestTitleHeadingLevel)) : Path.GetFileName(NotePath);
        if (await fileDialogs.PickFileToSaveAsync(suggestedName, NoteFolder) is not { } path)
        {
            return false;
        }

        var isSameFile = NotePath is not null && RecentItems.SamePath(path, NotePath);
        if (!isSameFile)
        {
            diskContent = null;
            chosenLineEnding = null;
        }

        if (!await SaveToAsync(path, text, askAboutLineEndings: isSameFile))
        {
            return false;
        }

        if (!isSameFile)
        {
            DeleteRecoveryCopy(recoveryKey);
            recoveryKey = RecoveryKey.For(path);
            savesOverListedCopy = false;
            NotePath = path;
            IsReadOnly = false;
            await ReloadProjectAsync();
            Watch();
            Changed?.Invoke();
        }

        return true;
    }

    // Asks Save, Don't Save, or Cancel when the note has unsaved changes. True means go ahead.
    public async Task<bool> ConfirmDiscardAsync()
    {
        if (!IsDirty)
        {
            return true;
        }

        switch (FileDialogs.ToUnsavedChanges(await Dialogs.ShowAsync(FileDialogs.UnsavedChanges(Title))))
        {
            case UnsavedChangesAnswer.Save:
                return await SaveOrSaveAsAsync();
            case UnsavedChangesAnswer.DontSave:
                DiscardChanges();
                return true;
            default:
                return false;
        }
    }

    // Saves with Save As when Save can't be used. True when the note was saved.
    public Task<bool> SaveOrSaveAsAsync() => IsReadOnly ? SaveAsAsync() : SaveAsync();

    // A recovery copy of the unsaved changes as they are now, for when there's no time to wait for the next one, such
    // as Windows ending the session. Null when there's nothing unsaved, or recovery copies are off.
    public RecoveryCopy? UnsavedCopy() => IsDirty && Settings.RecoveryCopies ? new RecoveryCopy(recoveryKey, Text.Text, clock.GetUtcNow()) : null;

    // The note is closing without its changes, so its recovery copy goes too.
    public void DiscardChanges() => DeleteRecoveryCopy(recoveryKey);

    // Saves an untitled note so a project file or a relative link has a folder. True when the note has a path.
    public async Task<bool> EnsureSavedAsync(string reason)
    {
        if (NotePath is not null)
        {
            return true;
        }

        return FileDialogs.ToSaveFirst(await Dialogs.ShowAsync(FileDialogs.SaveFirstFor(reason))) && await SaveAsAsync();
    }

    // The project file beside the note, created when first needed. Null for an untitled note.
    public async Task<YamlSettingsFile?> ProjectFileAsync()
    {
        if (NoteFolder is null)
        {
            return null;
        }

        return Project ??= await YamlSettingsFile.LoadAsync(Path.Combine(NoteFolder, ProjectFileName));
    }

    public void ApplySettings()
    {
        var previousSpellcheck = Settings.Spellcheck;
        Settings = NoteSettings.Resolve(definitions, userData.Settings, Project);
        if (hasSettingsBaseline && settingsNotePath == NotePath && previousSpellcheck != Settings.Spellcheck)
        {
            SpellcheckSettingChanged?.Invoke();
        }

        settingsNotePath = NotePath;
        hasSettingsBaseline = true;
        foreach (var problem in Settings.Problems)
        {
            logger.LogWarning("{Problem}", problem);
        }

        Scheduler.Configure(Settings.Delay, Settings.MaximumInterval);
        UpdateTitle(titleText);
        if (IsDirty)
        {
            // Unsaved changes are written on the new schedule, so turning Auto Save on saves them without waiting
            // for the next edit.
            Scheduler.Edited(clock.GetUtcNow());
            ArmTimer();
        }

        Changed?.Invoke();
    }

    // Loading a note's project file isn't a change to its settings, so it doesn't raise SpellcheckSettingChanged.
    public async Task ReloadProjectAsync()
    {
        await ReadProjectAsync();
        hasSettingsBaseline = false;
        ApplySettings();
    }

    // Another note's Project Settings page changed the project file this note shares, which is a settings change.
    public async Task RefreshProjectAsync()
    {
        await ReadProjectAsync();
        ApplySettings();
    }

    public bool SharesProjectWith(NoteDocument other) =>
        other == this || (NoteFolder is { } folder && other.NoteFolder is { } otherFolder && RecentItems.SamePath(folder, otherFolder));

    private async Task ReadProjectAsync()
    {
        var projectPath = NoteFolder is null ? null : Path.Combine(NoteFolder, ProjectFileName);
        Project = projectPath is not null && File.Exists(projectPath) ? await YamlSettingsFile.LoadAsync(projectPath) : null;
        if (Project?.Error is { } error)
        {
            logger.LogWarning("{Problem}", error);
        }
    }

    public async Task SaveOnFocusLossAsync()
    {
        if (IsDirty && CanAutoSave && Settings.SaveOnFocusLoss)
        {
            await SaveAsync();
        }
    }

    public async Task SaveOnTabSwitchAsync()
    {
        if (IsDirty && CanAutoSave && Settings.SaveOnTabSwitch)
        {
            await SaveAsync();
        }
    }

    public void Dispose()
    {
        dueTimer.Dispose();
        watch?.Dispose();
        Text.Edited -= Edited;
    }

    private bool CanAutoSave => Settings.AutoSave && NotePath is not null && !IsReadOnly;

    private void Edited(bool isDirty)
    {
        Scheduler.Edited(clock.GetUtcNow());
        ArmTimer();
        SetDirty(isDirty);
    }

    private void ShowNote(string? path, TextFileContent? content)
    {
        NotePath = path;
        diskContent = content;
        chosenLineEnding = null;
        IsReadOnly = content is { IsValidUtf8: false };
        Project = null;
        recoveryKey = RecoveryKey.For(path);
        savesOverListedCopy = false;
        fileChangedAfterCopy = false;
        Scheduler.Written();
        IsDirty = false;
        titleText = content?.Text ?? "";
        Watch();
        ApplySettings();
        NoteLoaded?.Invoke();
    }

    // Saves to the note's own file, asking first when the save would leave other changes behind. Save As keeps both.
    private async Task<bool> SaveInPlaceAsync(string text)
    {
        if (OtherChangesAlert(text) is { } alert)
        {
            switch (FileDialogs.ToOtherChanges(await Dialogs.ShowAsync(alert)))
            {
                case OtherChangesAnswer.SaveAs:
                    return await SaveAsAsync();
                case null:
                    return false;
            }

            if (!fileChangedAfterCopy)
            {
                savesOverListedCopy = true;
            }
        }

        return await SaveToAsync(NotePath!, text, askAboutLineEndings: true);
    }

    // A restored copy whose file was saved after it was written, until the first save. Otherwise a copy of this note
    // in the recovery tab with other text, until the user chooses to save over it once.
    private DialogRequest? OtherChangesAlert(string text)
    {
        if (fileChangedAfterCopy)
        {
            return FileDialogs.FileChangedAfterCopy();
        }

        return !savesOverListedCopy && listedCopies.HasOtherChanges(NotePath!, text) ? FileDialogs.ListedCopyHasOtherChanges() : null;
    }

    private async Task<bool> SaveToAsync(string path, string text, bool askAboutLineEndings)
    {
        var ending = askAboutLineEndings ? await LineEndingForAsync() : Settings.LineEnding;
        if (ending is null)
        {
            return false;
        }

        try
        {
            await TextFile.WriteAsync(path, text, ending.Value, diskContent?.HasByteOrderMark ?? false);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            logger.LogError(exception, "Couldn't save {Path}.", path);
            await Dialogs.ShowAsync(FileDialogs.Message("Couldn't Save", $"\"{path}\" couldn't be saved: {exception.Message}"));
            return false;
        }

        chosenLineEnding = ending;
        diskContent = new TextFileContent(text, ending == LineEnding.CrLf ? DetectedLineEndings.CrLf : DetectedLineEndings.Lf, diskContent?.HasByteOrderMark ?? false, IsValidUtf8: true);
        Text.MarkSaved(text);
        DeleteRecoveryCopy(recoveryKey);
        fileChangedAfterCopy = false;
        Scheduler.Written();
        UpdateTitle(text);
        SetDirty(Text.IsDirty);
        await RememberRecentFilesAsync(RecentItems.Add(RecentFiles, path, saving.RecentItemLimit));
        return true;
    }

    // The ending a save uses. A file whose endings differ from the setting asks once per opening, unless an
    // answer was remembered. Null means the user cancelled the save.
    private async Task<LineEnding?> LineEndingForAsync()
    {
        var setting = Settings.LineEnding;
        if (chosenLineEnding is { } chosen)
        {
            return chosen;
        }

        return diskContent?.LineEndings switch
        {
            DetectedLineEndings.Mixed => await MixedLineEndingAsync(setting),
            DetectedLineEndings.Lf or DetectedLineEndings.CrLf when LineEndings.AsSingle(diskContent.LineEndings) != setting =>
                await MismatchedLineEndingAsync(LineEndings.AsSingle(diskContent.LineEndings)!.Value, setting),
            _ => setting,
        };
    }

    private async Task<LineEnding?> MismatchedLineEndingAsync(LineEnding fileEnding, LineEnding setting)
    {
        if (FileDialogs.FromRememberedMismatch(userData.State.Get(UserData.LineEndingAnswerKey)) is { } convert)
        {
            return convert ? setting : fileEnding;
        }

        var answer = FileDialogs.ToLineEndingMismatch(await Dialogs.ShowAsync(FileDialogs.LineEndingMismatch(fileEnding, setting)), fileEnding, setting);
        if (answer is null)
        {
            return null;
        }

        if (answer.Remember)
        {
            userData.State.Set(UserData.LineEndingAnswerKey, FileDialogs.ToRememberedMismatch(answer.Ending == setting));
            await UserFiles.SaveAsync(userData.State, Dialogs, logger);
        }

        return answer.Ending;
    }

    private async Task<LineEnding?> MixedLineEndingAsync(LineEnding setting)
    {
        var remembered = userData.State.Get(UserData.MixedLineEndingAnswerKey);
        if (FileDialogs.IsMixedAnswer(remembered))
        {
            return FileDialogs.ResolveMixedAnswer(remembered!, setting);
        }

        var result = await Dialogs.ShowAsync(FileDialogs.MixedLineEndings(setting));
        if (FileDialogs.ToMixedLineEndings(result) is not { } answer)
        {
            return null;
        }

        if (result!.IsChecked(FileDialogs.DoNotAskAgain))
        {
            userData.State.Set(UserData.MixedLineEndingAnswerKey, answer);
            await UserFiles.SaveAsync(userData.State, Dialogs, logger);
        }

        return FileDialogs.ResolveMixedAnswer(answer, setting);
    }

    private async Task WriteRecoveryCopyAsync(string text)
    {
        try
        {
            await recovery.WriteAsync(recoveryKey, text, clock.GetUtcNow());
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            logger.LogError(exception, "Couldn't write a recovery copy.");
        }
    }

    private void Watch()
    {
        watch?.Dispose();
        watch = NotePath is null ? null : watcher.Watch(NotePath, () => dispatch(CheckDiskAsync), () => dispatch(CheckDiskAsync));
    }

    // Our own saves also stir the watcher, so the file is compared with what was last read or written.
    private async Task CheckDiskAsync()
    {
        if (checkingDisk || NotePath is null)
        {
            return;
        }

        checkingDisk = true;
        try
        {
            if (!File.Exists(NotePath))
            {
                await HandleFileGoneAsync();
                return;
            }

            var content = await TextFile.ReadAsync(NotePath);
            if (content.Text != diskContent?.Text)
            {
                await HandleOutsideChangeAsync(content);
            }
        }
        catch (IOException exception)
        {
            logger.LogWarning(exception, "Couldn't check {Path} for outside changes.", NotePath);
        }
        finally
        {
            checkingDisk = false;
        }
    }

    private async Task HandleOutsideChangeAsync(TextFileContent content)
    {
        var reload = !IsDirty || FileDialogs.ToOutsideChange(await Dialogs.ShowAsync(FileDialogs.OutsideChange(Title))) == OutsideChangeAnswer.Reload;
        diskContent = content;
        chosenLineEnding = null;
        if (reload)
        {
            Text.Load(content.Text);
            DeleteRecoveryCopy(recoveryKey);
            Scheduler.Written();
            UpdateTitle(content.Text);
            SetDirty(false);
            NoteLoaded?.Invoke();
        }
        else
        {
            Text.MarkSaved(content.Text);
        }
    }

    private async Task HandleFileGoneAsync()
    {
        if (diskContent is null)
        {
            return;
        }

        diskContent = null;
        Text.MarkUnsaved();
        SetDirty(true);
        await Dialogs.ShowAsync(FileDialogs.Message("File Not Found",
            $"\"{NotePath}\" was deleted or moved by another program. The note is still open; saving it creates the file again."));
    }

    private void ArmTimer()
    {
        if (Scheduler.DueAt is not { } due)
        {
            dueTimer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
            return;
        }

        var wait = due - clock.GetUtcNow();
        dueTimer.Change(wait < TimeSpan.Zero ? TimeSpan.Zero : wait, Timeout.InfiniteTimeSpan);
    }

    private void DeleteRecoveryCopy(RecoveryKey key)
    {
        try
        {
            recovery.Delete(key);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            logger.LogError(exception, "Couldn't delete a recovery copy.");
        }
    }

    private async Task RememberRecentFilesAsync(IReadOnlyList<string> recentFiles)
    {
        if (recentFiles.SequenceEqual(RecentFiles))
        {
            return;
        }

        userData.State.SetList(UserData.RecentFilesKey, recentFiles);
        Changed?.Invoke();
        await UserFiles.SaveAsync(userData.State, Dialogs, logger);
    }

    private void SetDirty(bool isDirty)
    {
        if (IsDirty == isDirty)
        {
            return;
        }

        IsDirty = isDirty;
        Changed?.Invoke();
    }

    // The text is kept so a settings change, such as a project file loading, can work the title out again.
    private void UpdateTitle(string text)
    {
        titleText = text;
        var title = NoteTitle.For(text, NotePath, Settings.LowestTitleHeadingLevel);
        if (Title == title)
        {
            return;
        }

        Title = title;
        Changed?.Invoke();
    }
}
