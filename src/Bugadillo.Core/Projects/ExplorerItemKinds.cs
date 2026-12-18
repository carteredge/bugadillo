using Bugadillo.Core.Files;

namespace Bugadillo.Core.Projects;

public enum ExplorerItemKind
{
    Folder,
    DataFolder,
    Note,
    Image,
    ProjectData,
    File,
}

// What the explorer shows each row as (docs/design.md, "Project explorer"). Project data is the project file, YAML
// files, and anything in a project's .bdproj folder; that folder itself is a data folder. Notes are the files that
// open in the editor; images are the ones notes can show.
public static class ExplorerItemKinds
{
    public static readonly IReadOnlySet<string> EditorExtensions = new HashSet<string>(NoteLinks.NoteExtensions, StringComparer.OrdinalIgnoreCase)
    {
        ".txt",
    };

    // Files edited as plain text (the editor's plain mode: no Markdown coloring, preview, formatting, or spellcheck):
    // text files, and the text formats of project data (the engineer's choice).
    public static readonly IReadOnlySet<string> PlainTextExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        ".txt", ".yaml", ".yml", ".json", Path.GetExtension(ProjectFile.FileName),
    };

    private static readonly HashSet<string> DataExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".yaml", ".yml", Path.GetExtension(ProjectFile.FileName),
    };

    public static ExplorerItemKind Of(ExplorerItem item)
    {
        if (item.IsFolder)
        {
            return IsDataFolderName(item.Name) ? ExplorerItemKind.DataFolder : ExplorerItemKind.Folder;
        }

        var extension = Path.GetExtension(item.Name);
        if (DataExtensions.Contains(extension) || IsInDataFolder(item.Path))
        {
            return ExplorerItemKind.ProjectData;
        }

        if (EditorExtensions.Contains(extension))
        {
            return ExplorerItemKind.Note;
        }

        return NoteLinks.ImageExtensions.Contains(extension) ? ExplorerItemKind.Image : ExplorerItemKind.File;
    }

    public static bool OpensInEditor(string path) => EditorExtensions.Contains(Path.GetExtension(path));

    public static bool IsPlainText(string? path) => path is not null && PlainTextExtensions.Contains(Path.GetExtension(path));

    // Project data isn't soft-opened: a single click only selects it.
    public static bool IsProjectData(string path) =>
        Of(new ExplorerItem(path, Path.GetFileName(path), Directory.Exists(path), Depth: 0, IsExpanded: false)) is ExplorerItemKind.ProjectData;

    private static bool IsDataFolderName(string name) => string.Equals(name, ProjectFile.DataFolderName, StringComparison.OrdinalIgnoreCase);

    private static bool IsInDataFolder(string path) =>
        Path.GetDirectoryName(path)?.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Any(IsDataFolderName) == true;
}
