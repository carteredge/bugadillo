namespace Bugadillo.Core.Hosting;

// Files on the clipboard, as Windows Explorer puts them there: their paths, and whether they were cut.
public sealed record ClipboardFiles(IReadOnlyList<string> Paths, bool IsCut);

// The clipboard's files, shared with Windows Explorer both ways, provided by the host app.
public interface IFileClipboard
{
    Task SetAsync(IReadOnlyList<string> paths, bool isCut);

    // Null when the clipboard holds no files.
    Task<ClipboardFiles?> GetAsync();

    // A cut was pasted, so the files are no longer waiting on the clipboard.
    Task ClearAsync();
}
