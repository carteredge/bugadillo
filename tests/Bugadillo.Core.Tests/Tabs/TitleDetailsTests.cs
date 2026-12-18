using Bugadillo.Core.Tabs;

namespace Bugadillo.Core.Tests.Tabs;

public sealed class TitleDetailsTests
{
    [Fact]
    public void NotesWithTheSameTitleInDifferentFolders_ShowJustTheFolderNamesThatDiffer()
    {
        var details = TitleDetails.For(
        [
            ("Plan", @"C:\Notes\Work\Drafts\plan.md"),
            ("Plan", @"C:\Notes\Home\Drafts\plan.md"),
            ("Plan", @"C:\Notes\Ideas\plan.md"),
            ("Other", @"C:\Notes\other.md"),
        ]);

        Assert.Equal(@"…\Work\Drafts", details[@"C:\Notes\Work\Drafts\plan.md"]);
        Assert.Equal(@"…\Home\Drafts", details[@"C:\Notes\Home\Drafts\plan.md"]);
        Assert.Equal(@"…\Ideas", details[@"C:\Notes\Ideas\plan.md"]);
        Assert.False(details.ContainsKey(@"C:\Notes\other.md"));
    }

    [Fact]
    public void NotesInTheSameFolder_ShowTheirFileNames_AfterTheFolderPartWhenOthersDiffer()
    {
        var details = TitleDetails.For(
        [
            ("Plan", @"C:\Notes\plan.md"),
            ("Plan", @"C:\Notes\plan-old.md"),
            ("Plan", @"C:\Archive\plan.md"),
        ]);

        Assert.Equal(@"…\Notes\plan.md", details[@"C:\Notes\plan.md"]);
        Assert.Equal(@"…\Notes\plan-old.md", details[@"C:\Notes\plan-old.md"]);
        Assert.Equal(@"…\Archive", details[@"C:\Archive\plan.md"]);
    }

    [Fact]
    public void AFolderThatEndsLikeAnother_ShowsItsWholePath_AndUntitledOrRepeatedNotesAreLeftOut()
    {
        var details = TitleDetails.For(
        [
            ("Plan", @"C:\A\B\plan.md"),
            ("Plan", @"C:\X\A\B\plan.md"),
            ("Plan", @"c:\x\a\b\PLAN.md"),
            ("Untitled", null),
            ("Untitled", null),
        ]);

        Assert.Equal(@"C:\A\B", details[@"C:\A\B\plan.md"]);
        Assert.Equal(@"…\X\A\B", details[@"C:\X\A\B\plan.md"]);
        Assert.Equal(2, details.Count);
    }
}
