using Bugadillo.Core.Projects;

namespace Bugadillo.Core.Tests.Projects;

public sealed class ExplorerVisibilityTests
{
    [Theory]
    [InlineData("note.md", false, false, true)]
    [InlineData("map.png", false, false, true)]
    [InlineData("readme.txt", false, false, true)]
    [InlineData("media", true, true, true)]
    [InlineData("styles", true, true, true)]
    [InlineData("index.yaml", false, true, false)]
    [InlineData("view.YML", false, false, false)]
    [InlineData("project.bdproj", false, true, false)]
    [InlineData(".git", true, true, false)]
    [InlineData(".bdproj", true, true, false)]
    [InlineData(".hidden", false, false, false)]
    [InlineData("tags", true, true, false)]
    [InlineData("Tags", true, true, false)]
    [InlineData("tags", true, false, true)]
    [InlineData("tags.md", false, true, true)]
    public void YamlFiles_DotNames_AndTheRootsTagsFolder_AreHidden(string name, bool isFolder, bool isInRoot, bool shown)
    {
        Assert.Equal(shown, ExplorerVisibility.IsShown(name, isFolder, isInRoot, showAllFiles: false));
        Assert.True(ExplorerVisibility.IsShown(name, isFolder, isInRoot, showAllFiles: true));
    }
}
