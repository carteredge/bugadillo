using Bugadillo.Core.Documents;

namespace Bugadillo.Core.Tabs;

// NewTab: the new-tab page. Note: a note's editor and preview. ProjectSettings: the settings page for the project
// of Document, the note it was opened from. Recovery: the recovery copies found at start, to restore or discard.
public enum TabKind
{
    NewTab,
    Note,
    ProjectSettings,
    Recovery,
}

public sealed class Tab
{
    public const string NewTabTitle = "New Tab";
    public const string ProjectSettingsTitle = "Project Settings";
    public const string RecoveryTitle = "Recovery";

    internal Tab(TabKind kind, NoteDocument? document)
    {
        Kind = kind;
        Document = document;
    }

    public string Id { get; } = Guid.NewGuid().ToString("N");

    public TabKind Kind { get; }

    public NoteDocument? Document { get; }

    public bool IsPinned { get; internal set; }

    public string Title => Kind switch
    {
        TabKind.NewTab => NewTabTitle,
        TabKind.ProjectSettings => ProjectSettingsTitle,
        TabKind.Recovery => RecoveryTitle,
        _ => Document!.Title,
    };

    public bool IsDirty => Kind == TabKind.Note && Document!.IsDirty;

    public bool IsNote => Kind == TabKind.Note;

    // A heading a link in another tab asked this tab to show once it's in view.
    public string? HeadingToShow { get; set; }

    // Where a tab moved from another window or reopened from the session was, for its new editor to start at;
    // cleared once used.
    public TabPlacement? StartPlacement { get; set; }

    // Where a note tab was when last read from its editor, for the session.
    public TabPlacement? Placement { get; set; }
}
