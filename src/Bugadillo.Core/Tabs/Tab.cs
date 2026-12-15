using Bugadillo.Core.Documents;

namespace Bugadillo.Core.Tabs;

// NewTab: the new-tab page. Note: a note's editor and preview. ProjectSettings: the settings page for the project
// of Document, the note it was opened from.
public enum TabKind
{
    NewTab,
    Note,
    ProjectSettings,
}

public sealed class Tab
{
    public const string NewTabTitle = "New Tab";
    public const string ProjectSettingsTitle = "Project Settings";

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
        _ => Document!.Title,
    };

    public bool IsDirty => Kind == TabKind.Note && Document!.IsDirty;

    public bool IsNote => Kind == TabKind.Note;

    // A heading a link in another tab asked this tab to show once it's in view.
    public string? HeadingToShow { get; set; }
}
