namespace Bugadillo.Core.Markdown;

public sealed class EditorSettings
{
    public const string SectionName = "Editor";

    public int FootnoteCleanupDelayMilliseconds { get; set; } = 1000;
}
