namespace Bugadillo.Core.Files;

// The Markdown a dropped file inserts: an image for image files, a link otherwise. The path is relative to the
// note's folder, with forward slashes. Spaces and parentheses are encoded so the link's target stays one piece.
// A file on another drive has no relative path, so it gets an absolute file:/// link.
public static class DroppedFileLinks
{
    private static readonly HashSet<string> ShortcutExtensions = new(StringComparer.OrdinalIgnoreCase) { ".url", ".download" };

    public static string For(string notePath, string droppedPath)
    {
        var target = Target(Path.GetDirectoryName(Path.GetFullPath(notePath))!, Path.GetFullPath(droppedPath));
        var name = Path.GetFileName(droppedPath);
        return NoteLinks.IsImage(droppedPath)
            ? $"![{EscapeText(Path.GetFileNameWithoutExtension(name))}]({target})"
            : $"[{EscapeText(name)}]({target})";
    }

    public static string ForAll(string notePath, IEnumerable<string> droppedPaths) =>
        string.Join("\n", droppedPaths.Select(path => For(notePath, path)));

    // A link or image dragged from a browser. The title is the link's text or the image's alt text when the drag
    // carries them. Otherwise it comes from the temporary file the browser hands over with the drag: a copy of the
    // image, or a shortcut named after the page. Null when the address isn't a web address.
    public static string? ForWebAddress(string address, string? droppedFileName, string? linkText = null)
    {
        if (!NoteLinks.IsWebAddress(address))
        {
            return null;
        }

        var trimmed = address.Trim();
        var target = EncodeWebAddress(trimmed);
        var fileName = droppedFileName ?? Uri.UnescapeDataString(new Uri(trimmed).AbsolutePath);
        var givenText = string.IsNullOrWhiteSpace(linkText) ? null : linkText.Trim();
        if (NoteLinks.IsImage(fileName))
        {
            return $"![{EscapeText(givenText ?? Path.GetFileNameWithoutExtension(fileName))}]({target})";
        }

        var title = givenText ?? ShortcutTitle(droppedFileName);
        return string.IsNullOrWhiteSpace(title) ? $"<{target}>" : $"[{EscapeText(title.Trim())}]({target})";
    }

    // Edge names the shortcut for an address bar drag "<page title>.download"; Windows shortcuts end in .url.
    private static string? ShortcutTitle(string? droppedFileName) =>
        droppedFileName is not null && ShortcutExtensions.Contains(Path.GetExtension(droppedFileName))
            ? Path.GetFileNameWithoutExtension(droppedFileName)
            : droppedFileName;

    private static string EncodeWebAddress(string address) => address
        .Replace(" ", "%20", StringComparison.Ordinal)
        .Replace("(", "%28", StringComparison.Ordinal)
        .Replace(")", "%29", StringComparison.Ordinal)
        .Replace("<", "%3C", StringComparison.Ordinal)
        .Replace(">", "%3E", StringComparison.Ordinal);

    private static string Target(string noteFolder, string droppedPath)
    {
        var relative = Path.GetRelativePath(noteFolder, droppedPath);
        return Path.IsPathRooted(relative)
            ? "file:///" + Encode(relative.Replace('\\', '/'))
            : Encode(relative.Replace('\\', '/'));
    }

    private static string Encode(string path) => path
        .Replace("%", "%25", StringComparison.Ordinal)
        .Replace(" ", "%20", StringComparison.Ordinal)
        .Replace("(", "%28", StringComparison.Ordinal)
        .Replace(")", "%29", StringComparison.Ordinal);

    private static string EscapeText(string text) => text
        .Replace("\\", "\\\\", StringComparison.Ordinal)
        .Replace("[", "\\[", StringComparison.Ordinal)
        .Replace("]", "\\]", StringComparison.Ordinal);
}
