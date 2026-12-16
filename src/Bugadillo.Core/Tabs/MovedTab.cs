using Bugadillo.Core.Documents;

namespace Bugadillo.Core.Tabs;

// A tab on its way to a new window. A note tab's note is held for it in transit, and the new window's tab takes
// over that hold.
public sealed record MovedTab(TabKind Kind, NoteDocument? Document, bool IsPinned, TabPlacement? Placement);

// Where a note tab was: its selection, the document position at the top of the editor, its mode, and the
// preview's scroll offset in pixels. A moved tab's editor starts here.
public sealed record TabPlacement(int Anchor, int Head, int Top, bool IsPreview, double PreviewScrollTop);
