namespace Bugadillo.Core.Files;

public enum LinkKind
{
    Web,
    Heading,
    Note,
    File,
    Folder,
    Program,
    Missing,
    NeedsSavedNote,
    Unsupported,
}

// Target is a URL for web links and a full path for local ones. Heading is the part after "#", decoded.
public sealed record LinkTarget(LinkKind Kind, string Target, string? Heading = null);

// What a link in a note points to. Relative links are relative to the note's folder, as Markdown viewers read
// them; an untitled note has no folder yet. Only web and mail links leave the computer: other schemes (for
// example, ms-settings: or javascript:) could start programs from a shared note, so they aren't followed.
public static class NoteLinks
{
    public static readonly IReadOnlySet<string> ImageExtensions = new HashSet<string>(LocalImages.ContentTypes.Keys, StringComparer.OrdinalIgnoreCase);

    public static readonly IReadOnlySet<string> NoteExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        ".md", ".markdown",
    };

    // Files Windows runs rather than opens; a link to one asks first.
    public static readonly IReadOnlySet<string> ProgramExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        ".exe", ".com", ".scr", ".pif", ".bat", ".cmd", ".ps1", ".psm1", ".vbs", ".vbe", ".js", ".jse", ".wsf", ".wsh",
        ".msi", ".msp", ".msc", ".cpl", ".hta", ".reg", ".jar", ".lnk", ".url", ".appref-ms", ".application", ".appx",
        ".msix", ".appinstaller",
    };

    private static readonly HashSet<string> WebSchemes = new(StringComparer.OrdinalIgnoreCase) { "http", "https", "mailto" };

    public static LinkTarget Resolve(string? notePath, string link)
    {
        var trimmed = Unbracket(link.Trim());
        if (trimmed.Length == 0)
        {
            return new LinkTarget(LinkKind.Unsupported, link);
        }

        if (trimmed.StartsWith('#'))
        {
            return new LinkTarget(LinkKind.Heading, notePath ?? "", Decode(trimmed[1..]));
        }

        if (Uri.TryCreate(trimmed, UriKind.Absolute, out var uri) && !uri.IsFile)
        {
            return IsWebScheme(uri)
                ? new LinkTarget(LinkKind.Web, uri.AbsoluteUri)
                : new LinkTarget(LinkKind.Unsupported, trimmed);
        }

        return Locate(notePath, trimmed) is { } local
            ? Classify(local.Path, local.Heading)
            : new LinkTarget(LinkKind.NeedsSavedNote, trimmed);
    }

    // The full path a link names on this computer, or null for web links, headings, and relative links in an
    // untitled note.
    public static string? LocalPath(string? notePath, string link)
    {
        var trimmed = Unbracket(link.Trim());
        if (trimmed.Length == 0 || trimmed.StartsWith('#') || (Uri.TryCreate(trimmed, UriKind.Absolute, out var uri) && !uri.IsFile))
        {
            return null;
        }

        return Locate(notePath, trimmed)?.Path;
    }

    public static bool IsImage(string path) => ImageExtensions.Contains(Path.GetExtension(path));

    // The link a note in this folder writes to the path: relative, or a file:/// address when it's on another drive.
    public static string LinkFrom(string noteFolder, string path)
    {
        var relative = Path.GetRelativePath(noteFolder, path);
        return Path.IsPathRooted(relative) ? FileAddress(relative) : Encode(relative.Replace('\\', '/'));
    }

    public static string FileAddress(string path) => "file:///" + Encode(path.Replace('\\', '/'));

    private static string Encode(string path) => path
        .Replace("%", "%25", StringComparison.Ordinal)
        .Replace(" ", "%20", StringComparison.Ordinal)
        .Replace("(", "%28", StringComparison.Ordinal)
        .Replace(")", "%29", StringComparison.Ordinal);

    public static bool IsWebAddress(string address) =>
        Uri.TryCreate(address.Trim(), UriKind.Absolute, out var uri) && IsWebScheme(uri);

    private static bool IsWebScheme(Uri uri) => WebSchemes.Contains(uri.Scheme);

    private static (string Path, string? Heading)? Locate(string? notePath, string link)
    {
        if (Uri.TryCreate(link, UriKind.Absolute, out var uri))
        {
            return (uri.LocalPath, HeadingOf(uri.Fragment));
        }

        if (notePath is null)
        {
            return null;
        }

        var hash = link.IndexOf('#');
        var path = hash < 0 ? link : link[..hash];
        var heading = hash < 0 ? null : HeadingOf(link[hash..]);
        var folder = Path.GetDirectoryName(Path.GetFullPath(notePath))!;
        return (Path.GetFullPath(Path.Combine(folder, Decode(path))), heading);
    }

    private static LinkTarget Classify(string path, string? heading)
    {
        if (Directory.Exists(path))
        {
            return new LinkTarget(LinkKind.Folder, path);
        }

        if (!File.Exists(path))
        {
            return new LinkTarget(LinkKind.Missing, path);
        }

        var extension = Path.GetExtension(path);
        if (NoteExtensions.Contains(extension))
        {
            return new LinkTarget(LinkKind.Note, path, heading);
        }

        return new LinkTarget(ProgramExtensions.Contains(extension) ? LinkKind.Program : LinkKind.File, path);
    }

    private static string? HeadingOf(string fragment) => fragment.Length > 1 ? Decode(fragment[1..]) : null;

    private static string Unbracket(string link) =>
        link.Length >= 2 && link[0] == '<' && link[^1] == '>' ? link[1..^1] : link;

    private static string Decode(string text) => Uri.UnescapeDataString(text);
}
