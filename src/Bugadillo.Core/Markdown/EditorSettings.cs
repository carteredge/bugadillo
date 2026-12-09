namespace Bugadillo.Core.Markdown;

public sealed class EditorSettings
{
    public const string SectionName = "Editor";

    public int FootnoteCleanupDelayMilliseconds { get; set; } = 1000;

    public int FindMatchCountLimit { get; set; } = 10000;

    public int DragThresholdPixels { get; set; } = 4;

    public int DragScrollMarginPixels { get; set; } = 24;

    // The toolbar's table picker is a square grid of this many rows and columns.
    public int TablePickerSize { get; set; } = 8;

    // The most rows or columns the Insert Table dialog accepts.
    public int TableSizeLimit { get; set; } = 100;
}
