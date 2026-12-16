namespace Bugadillo.UI;

// One row of a FileList: what the row's link shows (a name, then a time and a folder when given), and its tooltip.
// Key tells the rows apart.
public sealed record FileListEntry(object Key, string Name, string? Folder, string Tooltip, string? Time = null);
