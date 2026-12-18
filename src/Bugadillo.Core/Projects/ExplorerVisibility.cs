namespace Bugadillo.Core.Projects;

// Which files and folders the explorer tree lists (docs/file-structure.md, "Visibility"): everything except YAML
// files (the project file included), names starting with a dot (such as .git and .bdproj), and the root's tags/
// folder, which gets its own section. Show All Files lists those too.
public static class ExplorerVisibility
{
    public const string TagsFolderName = "tags";

    private static readonly string[] HiddenExtensions = [".yaml", ".yml", Path.GetExtension(ProjectFile.FileName)];

    public static bool IsShown(string name, bool isFolder, bool isInRoot, bool showAllFiles)
    {
        if (showAllFiles)
        {
            return true;
        }

        if (name.StartsWith('.'))
        {
            return false;
        }

        if (isFolder)
        {
            return !(isInRoot && string.Equals(name, TagsFolderName, StringComparison.OrdinalIgnoreCase));
        }

        return !HiddenExtensions.Contains(Path.GetExtension(name), StringComparer.OrdinalIgnoreCase);
    }
}
