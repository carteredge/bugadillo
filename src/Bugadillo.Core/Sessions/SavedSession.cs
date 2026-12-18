using System.Text.Json.Serialization;
using Bugadillo.Core.Hosting;
using Bugadillo.Core.Tabs;

namespace Bugadillo.Core.Sessions;

// The windows open when the session was last recorded, in the order they were opened. See docs/design.md,
// "Session restore".
public sealed record SavedSession(IReadOnlyList<SavedWindow> Windows);

// A window: its tab groups, which group was active (an index into the groups in layout order), where the window was
// on the desktop, its open project's folder, and which of the project's folders were expanded (relative to it).
public sealed record SavedWindow(
    SavedNode Layout,
    int ActiveGroup,
    WindowFrame? Frame = null,
    string? DesktopId = null,
    string? Project = null,
    IReadOnlyList<string>? ExpandedFolders = null);

// A part of a window's layout: a group of tabs, or a split of other parts, as in GroupLayout.
[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(SavedGroup), "group")]
[JsonDerivedType(typeof(SavedSplit), "split")]
public abstract record SavedNode;

// ActiveTab indexes Tabs; -1 when the active tab wasn't recorded.
public sealed record SavedGroup(IReadOnlyList<SavedTab> Tabs, int ActiveTab) : SavedNode;

// Sizes are the children's shares of the split, adding up to 1.
public sealed record SavedSplit(SplitOrientation Orientation, IReadOnlyList<SavedNode> Children, IReadOnlyList<double> Sizes) : SavedNode;

// A note tab names its note's file, the recovery copy of its unsaved changes (recorded only while the app runs,
// for a crash or a Windows restart, or kept for a note whose file is gone), where it was, and whether it was
// soft-opened. A Project Settings tab names the note it was opened from.
public sealed record SavedTab(
    TabKind Kind,
    string? Path = null,
    string? RecoveryId = null,
    bool IsPinned = false,
    TabPlacement? Placement = null,
    bool IsSoft = false);
