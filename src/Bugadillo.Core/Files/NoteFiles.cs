namespace Bugadillo.Core.Files;

// Notes are the files links are written in: .md and .markdown anywhere under a folder, except in folders whose names
// start with a dot (such as .git and .bdproj), which hold no notes. Folders that can't be read are skipped.
public static class NoteFiles
{
    private static readonly EnumerationOptions Options = new() { IgnoreInaccessible = true };

    public static IEnumerable<string> In(string folder)
    {
        foreach (var file in Directory.EnumerateFiles(folder, "*", Options).Where(path => NoteLinks.NoteExtensions.Contains(Path.GetExtension(path))))
        {
            yield return file;
        }

        foreach (var child in Directory.EnumerateDirectories(folder, "*", Options).Where(path => !Path.GetFileName(path).StartsWith('.')))
        {
            foreach (var file in In(child))
            {
                yield return file;
            }
        }
    }
}
