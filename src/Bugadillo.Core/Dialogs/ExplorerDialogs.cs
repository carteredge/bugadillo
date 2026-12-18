namespace Bugadillo.Core.Dialogs;

public enum NameClashAnswer
{
    Replace,
    Skip,
    KeepBoth,
}

// A name clash answer, and whether it's for every other clash in the same paste or drop.
public sealed record NameClashChoice(NameClashAnswer Answer, bool ForAll);

// The project explorer's questions (docs/design.md, "Project explorer"), worded as the engineer chose: a title and
// choices, naming the item when there's one.
public static class ExplorerDialogs
{
    public const string DoNotAskAgain = FileDialogs.DoNotAskAgain;
    public const string ApplyToAll = "applyToAll";

    private const string Recycle = "recycle";
    private const string Delete = "delete";
    private const string Replace = "replace";
    private const string Skip = "skip";
    private const string KeepBoth = "keepBoth";
    private const string Update = "update";
    private const string DontUpdate = "dontUpdate";
    private const string Cancel = "cancel";

    private static readonly DialogCheckbox DoNotAskAgainBox = new(DoNotAskAgain, "Do not ask again", IsChecked: false);

    public static DialogRequest MoveToRecycleBin(IReadOnlyList<string> paths) => new(
        $"Move {Naming(paths)} to the Recycle Bin?",
        null,
        [new(Recycle, "Move to Recycle Bin", IsDefault: true), new(Cancel, "Cancel")],
        Checkboxes: [DoNotAskAgainBox]);

    public static bool ToMoveToRecycleBin(DialogResult? result) => result?.Choice == Recycle;

    // Cancel is the default, so Enter doesn't delete for good.
    public static DialogRequest DeletePermanently(IReadOnlyList<string> paths) => new(
        $"Permanently Delete {Naming(paths)}?",
        null,
        [new(Delete, "Delete"), new(Cancel, "Cancel", IsDefault: true)],
        Checkboxes: [DoNotAskAgainBox]);

    public static bool ToDeletePermanently(DialogResult? result) => result?.Choice == Delete;

    // "Apply to all" is offered only when more clashes follow.
    public static DialogRequest NameClash(string path, bool moreFollow) => new(
        $"\"{Path.GetFileName(path)}\" Already Exists",
        null,
        [new(Replace, "Replace"), new(Skip, "Skip"), new(KeepBoth, "Keep Both", IsDefault: true), new(Cancel, "Cancel")],
        Checkboxes: moreFollow ? [new(ApplyToAll, "Apply to all", IsChecked: false)] : null);

    // Null when canceled.
    public static NameClashChoice? ToNameClash(DialogResult? result) => result?.Choice switch
    {
        Replace => new NameClashChoice(NameClashAnswer.Replace, result.IsChecked(ApplyToAll)),
        Skip => new NameClashChoice(NameClashAnswer.Skip, result.IsChecked(ApplyToAll)),
        KeepBoth => new NameClashChoice(NameClashAnswer.KeepBoth, result.IsChecked(ApplyToAll)),
        _ => null,
    };

    public static DialogRequest UpdateLinks(IReadOnlyList<string> paths) => new(
        $"Update Links to {Naming(paths)}?",
        null,
        [new(Update, "Update", IsDefault: true), new(DontUpdate, "Don't Update")],
        Checkboxes: [DoNotAskAgainBox]);

    // Closing the dialog leaves the links as they are.
    public static bool ToUpdateLinks(DialogResult? result) => result?.Choice == Update;

    private static string Naming(IReadOnlyList<string> paths) =>
        paths.Count == 1 ? $"\"{Path.GetFileName(paths[0])}\"" : $"{paths.Count} Items";
}
