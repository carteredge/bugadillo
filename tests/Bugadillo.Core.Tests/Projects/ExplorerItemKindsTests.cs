using Bugadillo.Core.Projects;

namespace Bugadillo.Core.Tests.Projects;

public sealed class ExplorerItemKindsTests
{
    private const string Root = @"C:\Project";

    private static ExplorerItemKind KindOf(string relativePath, bool isFolder = false) =>
        ExplorerItemKinds.Of(new ExplorerItem(Path.Combine(Root, relativePath), Path.GetFileName(relativePath), isFolder, Depth: 0, IsExpanded: false));

    [Theory]
    [InlineData("Chapters", ExplorerItemKind.Folder)]
    [InlineData(@"Chapters\.git", ExplorerItemKind.Folder)]
    [InlineData(".bdproj", ExplorerItemKind.DataFolder)]
    [InlineData(@"Inner\.BDPROJ", ExplorerItemKind.DataFolder)]
    public void Folders_AreDataFolders_OnlyWhenNamedBdproj(string path, ExplorerItemKind kind) =>
        Assert.Equal(kind, KindOf(path, isFolder: true));

    [Theory]
    [InlineData("project.bdproj")]
    [InlineData("index.yaml")]
    [InlineData(@"Chapters\view.YML")]
    [InlineData(@".bdproj\dictionary.txt")]
    [InlineData(@".bdproj\later\anything.png")]
    [InlineData(@"Inner\.bdproj\notes.md")]
    public void TheProjectFile_YamlFiles_AndAnythingInADataFolder_AreProjectData(string path) =>
        Assert.Equal(ExplorerItemKind.ProjectData, KindOf(path));

    [Theory]
    [InlineData("intro.md", ExplorerItemKind.Note)]
    [InlineData("long.MARKDOWN", ExplorerItemKind.Note)]
    [InlineData(@"Chapters\plain.txt", ExplorerItemKind.Note)]
    [InlineData("map.png", ExplorerItemKind.Image)]
    [InlineData("photo.JPEG", ExplorerItemKind.Image)]
    [InlineData("logo.svg", ExplorerItemKind.Image)]
    [InlineData("report.pdf", ExplorerItemKind.File)]
    [InlineData("run.bat", ExplorerItemKind.File)]
    [InlineData("Makefile", ExplorerItemKind.File)]
    [InlineData("bdproj.md", ExplorerItemKind.Note)]
    public void OtherFiles_AreNotes_Images_OrPlainFiles(string path, ExplorerItemKind kind) =>
        Assert.Equal(kind, KindOf(path));

    [Theory]
    [InlineData(@"C:\Project\a.md", true)]
    [InlineData(@"C:\Project\a.Markdown", true)]
    [InlineData(@"C:\Project\a.TXT", true)]
    [InlineData(@"C:\Project\a.png", false)]
    [InlineData(@"C:\Project\project.bdproj", false)]
    public void OnlyNotesAndTextFiles_OpenInTheEditor(string path, bool opens) =>
        Assert.Equal(opens, ExplorerItemKinds.OpensInEditor(path));
}
