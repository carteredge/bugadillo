using Bugadillo.Core.Documents;

namespace Bugadillo.Core.Tabs;

// NewTab: the new-tab page. Note: a note's editor and preview. ProjectSettings: the settings page for a project, whose
// Document stands for the project's file (NoteDocument.IsProjectSettings). Recovery: the recovery copies found at
// start, to restore or discard.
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

    // Opened with a single click in the explorer: shown in italics, and reused by the group's next single click until
    // it's kept (double-clicked, pinned, edited, or opened again another way). See docs/design.md, "Soft-opened tabs".
    public bool IsSoft { get; internal set; }

    public string Title => Kind switch
    {
        TabKind.NewTab => NewTabTitle,
        TabKind.ProjectSettings => ProjectSettingsTitle,
        TabKind.Recovery => RecoveryTitle,
        _ => Document!.Title,
    };

    public bool IsDirty => Kind == TabKind.Note && Document!.IsDirty;

    public bool IsNote => Kind == TabKind.Note;

    // Note tabs hold their notes open, and a Project Settings tab its own document for the project.
    public bool HoldsDocument => Kind is TabKind.Note or TabKind.ProjectSettings;

    public bool IsMissing => Kind == TabKind.Note && Document!.IsMissing;

    // The next time this tab becomes the active one, it leaves focus where it is, as after a single click in the
    // explorer, which keeps the explorer focused. Cleared once the tab is shown.
    public bool LeavesFocus { get; set; }

    // A heading a link in another tab asked this tab to show once it's in view.
    public string? HeadingToShow { get; set; }

    // Where a tab moved from another window or reopened from the session was, for its new editor to start at;
    // cleared once used.
    public TabPlacement? StartPlacement { get; set; }

    // Where a note tab was when last read from its editor, for the session.
    public TabPlacement? Placement { get; set; }
}
