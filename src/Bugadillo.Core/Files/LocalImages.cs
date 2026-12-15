namespace Bugadillo.Core.Files;

// Images on this computer, shown in the preview. The page can't load files from disk, so a local image's address
// is rewritten to this made-up host, and the host program answers requests for it with the file. Only image
// files are served, so a note can't use the address to read anything else.
public static class LocalImages
{
    public const string Host = "local-image.bugadillo";
    public const string Origin = "https://" + Host;
    private const string PathParameter = "path=";

    public static readonly IReadOnlyDictionary<string, string> ContentTypes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        [".png"] = "image/png",
        [".jpg"] = "image/jpeg",
        [".jpeg"] = "image/jpeg",
        [".gif"] = "image/gif",
        [".svg"] = "image/svg+xml",
        [".webp"] = "image/webp",
        [".bmp"] = "image/bmp",
        [".ico"] = "image/x-icon",
        [".avif"] = "image/avif",
    };

    // Null leaves the address as written: web and data images, and relative ones in an untitled note.
    public static string? AddressFor(string? notePath, string source) =>
        source.StartsWith("data:", StringComparison.OrdinalIgnoreCase) || NoteLinks.LocalPath(notePath, source) is not { } path
            ? null
            : $"{Origin}/?{PathParameter}{Uri.EscapeDataString(path)}";

    // The image file a request asks for, or null if the request isn't for an image this host serves.
    public static string? PathFor(Uri request)
    {
        if (!string.Equals(request.Host, Host, StringComparison.OrdinalIgnoreCase) || !request.Query.StartsWith("?" + PathParameter, StringComparison.Ordinal))
        {
            return null;
        }

        var path = Uri.UnescapeDataString(request.Query[(PathParameter.Length + 1)..]);
        return Path.IsPathFullyQualified(path) && NoteLinks.IsImage(path) ? path : null;
    }

    public static string ContentType(string path) => ContentTypes[Path.GetExtension(path)];
}
