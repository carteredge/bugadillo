namespace Bugadillo.Core.Markdown;

public sealed class EditorSettings
{
    public const string SectionName = "Editor";

    public int FootnoteCleanupDelayMilliseconds { get; set; } = 1000;

    public int FindMatchCountLimit { get; set; } = 10000;

    public int DragThresholdPixels { get; set; } = 4;

    public int DragScrollMarginPixels { get; set; } = 24;

    // Dragging a divider stops before either tab group gets smaller than this.
    public int MinimumGroupSizePixels { get; set; } = 120;

    // A tab dropped this close to a group's edge (as a fraction of its width or height) splits the group there.
    public double GroupDropEdgeFraction { get; set; } = 0.25;

    // A new window opens this far right of and below the window it came from, the same size.
    public int NewWindowOffsetPixels { get; set; } = 30;

    // The toolbar's table picker is a square grid of this many rows and columns.
    public int TablePickerSize { get; set; } = 8;

    // The most rows or columns the Insert Table dialog accepts.
    public int TableSizeLimit { get; set; } = 100;
}
