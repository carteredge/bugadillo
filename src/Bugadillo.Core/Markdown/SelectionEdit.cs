namespace Bugadillo.Core.Markdown;

// An edit to the note, and where the selection should be once it is applied.
public sealed record SelectionEdit(TextEdit Edit, int SelectionFrom, int SelectionTo);
