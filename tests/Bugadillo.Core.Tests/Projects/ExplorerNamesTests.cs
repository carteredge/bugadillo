using Bugadillo.Core.Projects;
using Bugadillo.Tests.Fakes;

namespace Bugadillo.Core.Tests.Projects;

public sealed class ExplorerNamesTests : IDisposable
{
    private readonly TemporaryFolder folder = new();

    public void Dispose() => folder.Dispose();

    [Theory]
    [InlineData("notes.md", true)]
    [InlineData("Chapter 2", true)]
    [InlineData("", false)]
    [InlineData("a:b", false)]
    [InlineData("what?", false)]
    [InlineData("trailing.", false)]
    [InlineData("trailing ", false)]
    [InlineData(" leading", false)]
    [InlineData("CON", false)]
    [InlineData("nul.txt", false)]
    [InlineData("console.md", true)]
    public void Names_AreValid_OnlyAsWindowsAcceptsThem(string name, bool valid) => Assert.Equal(valid, ExplorerNames.IsValid(name));

    [Theory]
    [InlineData("plan", "plan.md")]
    [InlineData("list.txt", "list.txt")]
    [InlineData("v1.2", "v1.2")]
    public void ANewFileWithoutAnExtension_BecomesANote(string name, string expected) => Assert.Equal(expected, ExplorerNames.ForNewFile(name));

    [Fact]
    public void AName_CanBeUsed_WhenItsFree_OrOnlyItsCaseChangesForTheItemBeingRenamed()
    {
        var taken = folder.File("taken.md");
        File.WriteAllText(taken, "");

        Assert.True(ExplorerNames.CanUse(folder.Path, "free.md"));
        Assert.False(ExplorerNames.CanUse(folder.Path, "taken.md"));
        Assert.False(ExplorerNames.CanUse(folder.Path, "bad|name.md"));
        Assert.True(ExplorerNames.CanUse(folder.Path, "Taken.md", renaming: taken));
        Assert.False(ExplorerNames.CanUse(folder.Path, "taken.md", renaming: folder.File("other.md")));
    }

    [Fact]
    public void ItemsThatKeepBoth_AreNumbered()
    {
        File.WriteAllText(folder.File("a.md"), "");
        File.WriteAllText(folder.File("a (2).md"), "");
        Directory.CreateDirectory(folder.File("Sub.old"));

        Assert.Equal(folder.File("a (3).md"), ExplorerNames.FreeName(folder.Path, "a.md", isFolder: false));
        Assert.Equal(folder.File("Sub.old (2)"), ExplorerNames.FreeName(folder.Path, "Sub.old", isFolder: true));
        Assert.True(ExplorerNames.Exists(folder.Path));
        Assert.False(ExplorerNames.Exists(folder.File("missing")));
    }
}
