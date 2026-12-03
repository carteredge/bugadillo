namespace Bugadillo.Core.Markdown;

public sealed class EditorSettings
{
    public const string SectionName = "Editor";

    public int FootnoteCleanupDelayMilliseconds { get; set; } = 1000;

    public int FindMatchCountLimit { get; set; } = 10000;

    public int DragThresholdPixels { get; set; } = 4;

    public int DragScrollMarginPixels { get; set; } = 24;
}
