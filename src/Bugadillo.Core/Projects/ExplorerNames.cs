namespace Bugadillo.Core.Projects;

// Names typed into the explorer's inline name box, and the names given to copies that keep both.
public static class ExplorerNames
{
    public const string DefaultExtension = ".md";

    private static readonly HashSet<string> ReservedNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
    };

    // A name Windows accepts for a file or folder: not empty, no characters it forbids, not ending in a space or
    // dot (which Windows would drop), and not a device name such as CON.
    public static bool IsValid(string name) =>
        name.Length > 0 &&
        name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 &&
        !name.EndsWith(' ') && !name.EndsWith('.') && !name.StartsWith(' ') &&
        !ReservedNames.Contains(Path.GetFileNameWithoutExtension(name));

    // A new file's name without an extension becomes a note.
    public static string ForNewFile(string name) => Path.HasExtension(name) ? name : name + DefaultExtension;

    // True if the name can be used in the folder: valid, and not taken by anything but the item being renamed (so
    // changing only the case of a name works).
    public static bool CanUse(string folder, string name, string? renaming = null)
    {
        if (!IsValid(name))
        {
            return false;
        }

        var path = Path.Combine(folder, name);
        return !Exists(path) || (renaming is not null && ProjectPaths.Same(path, renaming));
    }

    // "name (2).md", then "name (3).md", and so on: the item kept beside one with the same name may be a different file
    // rather than a copy, so it's numbered rather than called a copy (the engineer's choice). A folder's whole name is
    // kept before the number.
    public static string FreeName(string folder, string name, bool isFolder)
    {
        var stem = isFolder ? name : Path.GetFileNameWithoutExtension(name);
        var extension = isFolder ? "" : Path.GetExtension(name);
        for (var number = 2; ; number++)
        {
            var candidate = $"{stem} ({number}){extension}";
            if (!Exists(Path.Combine(folder, candidate)))
            {
                return Path.Combine(folder, candidate);
            }
        }
    }

    public static bool Exists(string path) => File.Exists(path) || Directory.Exists(path);
}
