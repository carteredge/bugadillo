namespace Bugadillo.Core.Tabs;

// What tells apart notes with the same title in one window, shown in subtler text after a tab's title (docs/design.md,
// "Tabs"; the engineer's choice). A note whose folder differs from the others' gets the end of its folder's path, just
// long enough to differ from every other folder (with "…\" before it when it's cut short), so usually only the folder
// names that differ. A note that shares its folder with another gets its file name, after the folder part if it has
// one. Notes with no file, or with a title no other note has, get nothing.
public static class TitleDetails
{
    private const string Shortened = "…" + "\\";

    // Paths are the notes' files; the result maps each path that needs a detail to it.
    public static IReadOnlyDictionary<string, string> For(IEnumerable<(string Title, string? Path)> notes)
    {
        var details = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var named = notes.Where(note => note.Path is not null).Select(note => (note.Title, Path: note.Path!))
            .DistinctBy(note => note.Path, StringComparer.OrdinalIgnoreCase);
        foreach (var sameTitle in named.GroupBy(note => note.Title).Where(group => group.Count() > 1))
        {
            var paths = sameTitle.Select(note => note.Path).ToList();
            foreach (var path in paths)
            {
                details[path] = DetailFor(path, paths.Where(other => !string.Equals(other, path, StringComparison.OrdinalIgnoreCase)).ToList());
            }
        }

        return details;
    }

    private static string DetailFor(string path, IReadOnlyList<string> others)
    {
        var folder = FolderOf(path);
        var otherFolders = others.Select(FolderOf).ToList();
        var differentFolders = otherFolders.Where(other => !string.Equals(other, folder, StringComparison.OrdinalIgnoreCase)).ToList();
        var sharesFolder = differentFolders.Count < otherFolders.Count;
        var folderPart = differentFolders.Count > 0 ? DistinctEnding(folder, differentFolders) : null;
        var fileName = sharesFolder ? Path.GetFileName(path) : null;
        return folderPart is not null && fileName is not null ? Path.Combine(folderPart, fileName) : folderPart ?? fileName!;
    }

    // The fewest trailing folder names that no other folder ends with.
    private static string DistinctEnding(string folder, IReadOnlyList<string> others)
    {
        var parts = Split(folder);
        var otherParts = others.Select(Split).ToList();
        for (var count = 1; count < parts.Length; count++)
        {
            var ending = Ending(parts, count);
            if (otherParts.All(other => !string.Equals(Ending(other, count), ending, StringComparison.OrdinalIgnoreCase)))
            {
                return Shortened + ending;
            }
        }

        return folder;
    }

    private static string FolderOf(string path) => Path.GetDirectoryName(Path.GetFullPath(path)) ?? path;

    private static string[] Split(string folder) => folder.Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries);

    private static string Ending(string[] parts, int count) => string.Join(Path.DirectorySeparatorChar, parts.TakeLast(count));
}
