using Bugadillo.Core.Files;

namespace Bugadillo.Core.Dialogs;

public enum UnsavedChangesAnswer
{
    Save,
    DontSave,
}

public enum OutsideChangeAnswer
{
    Reload,
    KeepMine,
}

public enum UnrestoredCopiesAnswer
{
    Delete,
    Keep,
}

public enum OtherChangesAnswer
{
    Save,
    SaveAs,
}

// The answer to a line-ending question, and whether to stop asking it.
public sealed record LineEndingAnswer(LineEnding Ending, bool Remember);

// The dialogs file handling asks, and how their answers turn into values. A null answer means canceled.
public static class FileDialogs
{
    public const string DoNotAskAgain = "doNotAskAgain";

    private const string Save = "save";
    private const string DontSave = "dontSave";
    private const string Cancel = "cancel";
    private const string Convert = "convert";
    private const string Keep = "keep";
    private const string Lf = "lf";
    private const string CrLf = "crlf";
    private const string Default = "default";
    private const string Reload = "reload";
    private const string KeepMine = "keepMine";
    private const string Delete = "delete";
    private const string SaveAs = "saveAs";
    private const string Ok = "ok";
    private const string SaveFirst = "saveFirst";

    public static DialogRequest UnsavedChanges(string title) => new(
        "Unsaved Changes",
        $"Save the changes to \"{title}\"?",
        [new(Save, "Save", IsDefault: true), new(DontSave, "Don't Save"), new(Cancel, "Cancel")]);

    // Asked once when closing several tabs or a window leaves notes with unsaved changes; answered like UnsavedChanges.
    public static DialogRequest UnsavedNotes(IReadOnlyList<string> titles) => new(
        "Unsaved Changes",
        "Save the changes to these notes?",
        [new(Save, "Save All", IsDefault: true), new(DontSave, "Don't Save"), new(Cancel, "Cancel")],
        Items: titles);

    public static UnsavedChangesAnswer? ToUnsavedChanges(DialogResult? result) => result?.Choice switch
    {
        Save => UnsavedChangesAnswer.Save,
        DontSave => UnsavedChangesAnswer.DontSave,
        _ => null,
    };

    public static DialogRequest LineEndingMismatch(LineEnding fileEnding, LineEnding settingEnding) => new(
        "Line Endings",
        $"This file uses {Name(fileEnding)} line endings, but the setting is {Name(settingEnding)}. Convert them? Converting changes every line of the file.",
        [new(Convert, $"Convert to {Name(settingEnding)}", IsDefault: true), new(Keep, $"Keep {Name(fileEnding)}"), new(Cancel, "Cancel")],
        Checkboxes: [new(DoNotAskAgain, "Do not ask again", IsChecked: false)]);

    public static LineEndingAnswer? ToLineEndingMismatch(DialogResult? result, LineEnding fileEnding, LineEnding settingEnding) => result?.Choice switch
    {
        Convert => new LineEndingAnswer(settingEnding, result.IsChecked(DoNotAskAgain)),
        Keep => new LineEndingAnswer(fileEnding, result.IsChecked(DoNotAskAgain)),
        _ => null,
    };

    public static DialogRequest MixedLineEndings(LineEnding settingEnding) => new(
        "Line Endings",
        "This file mixes LF and CRLF line endings. Which should it use?",
        [new(Lf, "LF"), new(CrLf, "CRLF"), new(Default, $"Default ({Name(settingEnding)})", IsDefault: true), new(Cancel, "Cancel")],
        Checkboxes: [new(DoNotAskAgain, "Do not ask again", IsChecked: false)]);

    // Remembered answers are stored as "lf", "crlf", or "default", so "default" keeps following the setting.
    public static string? ToMixedLineEndings(DialogResult? result) => result?.Choice is Lf or CrLf or Default ? result.Choice : null;

    public static LineEnding ResolveMixedAnswer(string answer, LineEnding settingEnding) => answer switch
    {
        Lf => LineEnding.Lf,
        CrLf => LineEnding.CrLf,
        _ => settingEnding,
    };

    public static bool IsMixedAnswer(string? answer) => answer is Lf or CrLf or Default;

    public static string ToRememberedMismatch(bool converted) => converted ? Convert : Keep;

    public static bool? FromRememberedMismatch(string? remembered) => remembered switch
    {
        Convert => true,
        Keep => false,
        _ => null,
    };

    public static DialogRequest OutsideChange(string title) => new(
        "File Changed",
        $"\"{title}\" was changed by another program, and it has unsaved changes here. Reload it and lose those changes, or keep your version? Keeping it overwrites the other program's changes on the next save.",
        [new(Reload, "Reload"), new(KeepMine, "Keep My Version", IsDefault: true)]);

    // Closing the dialog without choosing keeps the user's version, which loses nothing until the next save.
    public static OutsideChangeAnswer ToOutsideChange(DialogResult? result) =>
        result?.Choice == Reload ? OutsideChangeAnswer.Reload : OutsideChangeAnswer.KeepMine;

    // Asked when the recovery tab closes while it still lists copies. Kept copies are listed again at the next start.
    // Keep comes first, where the focus starts, so Enter doesn't delete anything.
    public static DialogRequest UnrestoredCopies() => new(
        "What do you want to do with recovered files?",
        null,
        [new(Keep, "Keep for Next Time", IsDefault: true), new(Delete, "Delete Them")],
        Layout: DialogLayout.Links);

    public static UnrestoredCopiesAnswer? ToUnrestoredCopies(DialogResult? result) => result?.Choice switch
    {
        Delete => UnrestoredCopiesAnswer.Delete,
        Keep => UnrestoredCopiesAnswer.Keep,
        _ => null,
    };

    // Saving a note while the recovery tab lists a copy of it with other text.
    public static DialogRequest ListedCopyHasOtherChanges() => OtherChanges("A Recovery Copy of This Note Has Other Changes");

    // Saving a restored copy over a file that was saved after the copy was written.
    public static DialogRequest FileChangedAfterCopy() => OtherChanges("The File Changed After This Recovery Copy");

    public static OtherChangesAnswer? ToOtherChanges(DialogResult? result) => result?.Choice switch
    {
        Save => OtherChangesAnswer.Save,
        SaveAs => OtherChangesAnswer.SaveAs,
        _ => null,
    };

    public static DialogRequest SaveFirstFor(string reason) => new(
        "Save the Note",
        $"The note hasn't been saved yet. {reason}",
        [new(SaveFirst, "Save...", IsDefault: true), new(Cancel, "Cancel")]);

    public static bool ToSaveFirst(DialogResult? result) => result?.Choice == SaveFirst;

    public static DialogRequest ProjectNotFound(string path) =>
        Message("Project Not Found", $"\"{path}\" no longer exists, so it will be removed from the recent projects.");

    // Notes the session named that no longer exist, listed after the session reopens.
    public static DialogRequest CouldNotReopen(IReadOnlyList<string> paths) =>
        new("Some Files Couldn't Be Reopened", null, [new(Ok, "OK", IsDefault: true)], Items: paths);

    public static DialogRequest Message(string title, string message) => new(title, message, [new(Ok, "OK", IsDefault: true)]);

    private static DialogRequest OtherChanges(string title) => new(
        title,
        null,
        [new(Save, "Save", IsDefault: true), new(SaveAs, "Save As...")],
        Layout: DialogLayout.Links);

    private static string Name(LineEnding ending) => ending == LineEnding.CrLf ? "CRLF" : "LF";
}
