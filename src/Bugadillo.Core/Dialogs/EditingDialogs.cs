using Bugadillo.Core.Markdown;

namespace Bugadillo.Core.Dialogs;

// The dialogs editing commands ask, and how their answers turn into options.
public static class EditingDialogs
{
    public const string Rows = "rows";
    public const string Columns = "columns";
    public const string Levels = "levels";

    private const string Keep = "keep";
    private const string Remove = "remove";
    private const string Inline = "inline";
    private const string Insert = "insert";
    private const string Ascending = "ascending";
    private const string Descending = "descending";
    private const string InPlace = "inPlace";
    private const string ByFirstLine = "byFirstLine";
    private const string Cancel = "cancel";

    private static readonly (SortContents Kind, string Id, string Label, bool CheckedAtFirst)[] BlockContents =
    [
        (SortContents.ListItems, "listItems", "List Items", true),
        (SortContents.TableRows, "tableRows", "Table Rows", false),
        (SortContents.Code, "code", "Code Contents", false),
        (SortContents.Quotes, "quotes", "Blockquote Contents", true),
    ];
    private const int DefaultTableSize = 3;

    public static DialogRequest FootnotesInSelection { get; } = new(
        "Clear Formatting",
        "The selection has footnote references. What should happen to them?",
        [
            new(Keep, "Keep footnotes", IsDefault: true),
            new(Remove, "Remove references"),
            new(Inline, "Inline the text"),
            new(Cancel, "Cancel"),
        ]);

    public static FootnoteClearing? ToFootnoteClearing(DialogResult? result) => result?.Choice switch
    {
        Keep => FootnoteClearing.Keep,
        Remove => FootnoteClearing.RemoveReferences,
        Inline => FootnoteClearing.InlineText,
        _ => null,
    };

    public static DialogRequest InsertTable(int sizeLimit) => new(
        "Insert Table",
        "The rows include the header row.",
        [new(Insert, "Insert", IsDefault: true), new(Cancel, "Cancel")],
        [
            new(Rows, "Rows", DefaultTableSize, 1, sizeLimit),
            new(Columns, "Columns", DefaultTableSize, 1, sizeLimit),
        ]);

    public static (int Rows, int Columns)? ToTableSize(DialogResult? result) =>
        result?.Choice == Insert ? (result.Values[Rows], result.Values[Columns]) : null;

    // Levels count from the top of what is sorted; the most offered is how deep the list goes, which sorts it all.
    public static DialogRequest CustomSort(int levelCount) => new(
        "Custom Sort",
        "How many levels of the list should be sorted, counting from the top?",
        [new(Ascending, "Sort A-Z", IsDefault: true), new(Descending, "Sort Z-A"), new(Cancel, "Cancel")],
        [new(Levels, "Levels", levelCount, 1, levelCount)]);

    // Asked when a sort covers several blocks, not all of them paragraphs. Only the kinds of block present are
    // offered; lists and quotes start checked, while table rows and code, whose order usually means something,
    // start unchecked.
    public static DialogRequest SortBlocks(SortContents present) => new(
        "Sort",
        null,
        [new(InPlace, "Sort Blocks in Place", IsDefault: true), new(ByFirstLine, "Sort Blocks by First Line")],
        Checkboxes: BlockContents
            .Where(content => present.HasFlag(content.Kind))
            .Select(content => new DialogCheckbox(content.Id, content.Label, content.CheckedAtFirst))
            .ToList(),
        Layout: DialogLayout.Links);

    public static SortOptions? ToBlockSort(DialogResult? result, SortOptions options)
    {
        var arrangement = result?.Choice switch
        {
            InPlace => BlockArrangement.InPlace,
            ByFirstLine => BlockArrangement.ByFirstLine,
            _ => (BlockArrangement?)null,
        };

        if (arrangement is null)
        {
            return null;
        }

        var contents = BlockContents.Where(content => result!.IsChecked(content.Id)).Aggregate(SortContents.None, (all, content) => all | content.Kind);
        return options with { Arrangement = arrangement.Value, Contents = contents };
    }

    public static (int Levels, bool Descending)? ToCustomSort(DialogResult? result) => result?.Choice switch
    {
        Ascending => (result.Values[Levels], false),
        Descending => (result.Values[Levels], true),
        _ => null,
    };
}
