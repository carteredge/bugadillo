namespace Bugadillo.Core.Dialogs;

// A word after a leading apostrophe, as in 'tis, could be either form, so adding it asks which one. The forms are
// links, like the Sort dialog's, and the ✕ cancels. A null answer means cancelled.
public static class SpellingDialogs
{
    private const string WithApostrophe = "withApostrophe";
    private const string WithoutApostrophe = "withoutApostrophe";

    public static DialogRequest ChooseApostrophe(string title, string word, string withApostrophe) => new(
        title,
        null,
        [new(WithApostrophe, withApostrophe), new(WithoutApostrophe, word, IsDefault: true)],
        Layout: DialogLayout.Links);

    public static string? ToChosenWord(DialogResult? result, string word, string withApostrophe) => result?.Choice switch
    {
        WithApostrophe => withApostrophe,
        WithoutApostrophe => word,
        _ => null,
    };
}
