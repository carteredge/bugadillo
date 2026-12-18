using Bugadillo.Core.Projects;

namespace Bugadillo.Core.Tests.Projects;

public sealed class OpenProjectsTests
{
    [Fact]
    public void ANotesProject_IsTheInnermostOpenFolderContainingIt()
    {
        var projects = new OpenProjects();
        projects.Add(@"C:\Notes\");
        projects.Add(@"C:\Notes\Work");

        Assert.Equal(@"C:\Notes", projects.RootFor(@"C:\Notes\a.md"));
        Assert.Equal(@"C:\Notes\Work", projects.RootFor(@"c:\notes\work\b.md"));
        Assert.Null(projects.RootFor(@"C:\Elsewhere\c.md"));
        Assert.Null(projects.RootFor(null));
        Assert.Equal([@"C:\Notes", @"C:\Notes\Work"], projects.Roots);
    }

    [Fact]
    public void RemovingAFolder_RemovesOneOpening()
    {
        var projects = new OpenProjects();
        projects.Add(@"C:\Notes");
        projects.Add(@"C:\Notes");

        projects.Remove(@"c:\notes\");
        Assert.Equal(@"C:\Notes", projects.RootFor(@"C:\Notes\a.md"));
        projects.Remove(@"C:\Notes");
        projects.Remove(@"C:\Notes");

        Assert.Empty(projects.Roots);
    }
}
