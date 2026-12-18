using Bugadillo.Core.Settings;

namespace Bugadillo.Core.Projects;

// project.bdproj, a project's settings in its root, and .bdproj/, its other data files. See docs/file-structure.md,
// "Project File".
public static class ProjectFile
{
    public const string FileName = "project.bdproj";
    public const string DataFolderName = ".bdproj";

    private const string VersionKey = "version";
    private const string CurrentVersion = "1";

    public static string In(string root) => Path.Combine(root, FileName);

    public static string DataFolderIn(string root) => Path.Combine(root, DataFolderName);

    // A project file that doesn't exist yet starts with its format version.
    public static void Start(YamlSettingsFile file)
    {
        if (!file.Exists)
        {
            file.Set(VersionKey, CurrentVersion);
        }
    }
}
