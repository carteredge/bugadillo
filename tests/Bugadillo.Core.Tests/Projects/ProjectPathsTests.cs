using Bugadillo.Core.Projects;

namespace Bugadillo.Core.Tests.Projects;

public sealed class ProjectPathsTests
{
    [Theory]
    [InlineData(@"C:\Notes\a.md", @"C:\Notes", true)]
    [InlineData(@"c:\notes\Sub\a.md", @"C:\Notes\", true)]
    [InlineData(@"C:\Notes", @"C:\Notes", true)]
    [InlineData(@"C:\Notes2\a.md", @"C:\Notes", false)]
    [InlineData(@"C:\Other\a.md", @"C:\Notes", false)]
    [InlineData(@"C:\a.md", @"C:\", true)]
    [InlineData(@"D:\a.md", @"C:\", false)]
    public void APathIsWithinAFolder_WithoutRegardToCase(string path, string folder, bool expected) =>
        Assert.Equal(expected, ProjectPaths.IsWithin(path, folder));

    [Fact]
    public void PathsCompareWithoutRegardToCaseOrATrailingSeparator()
    {
        Assert.True(ProjectPaths.Same(@"C:\Notes\", @"c:\notes"));
        Assert.False(ProjectPaths.Same(@"C:\Notes", @"C:\Notes2"));
        Assert.Equal(@"C:\Notes", ProjectPaths.Normalize(@"C:\Notes\Sub\..\"));
    }

    [Fact]
    public void AProjectsId_IsAShortStableHashOfItsPath()
    {
        var id = ProjectPaths.IdOf(@"C:\Notes");

        Assert.Equal(16, id.Length);
        Assert.Matches("^[0-9a-f]+$", id);
        Assert.Equal(id, ProjectPaths.IdOf(@"c:\notes\"));
        Assert.NotEqual(id, ProjectPaths.IdOf(@"C:\Other"));
    }
}
