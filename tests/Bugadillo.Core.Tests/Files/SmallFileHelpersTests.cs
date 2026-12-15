using Bugadillo.Core.Files;

namespace Bugadillo.Core.Tests.Files;

public sealed class NoteTitleTests
{
    [Theory]
    [InlineData("# Shopping List\n\ntext", "Shopping List")]
    [InlineData("intro\n\n# **Bold** [Link](x.md) #\n", "Bold Link")]
    [InlineData("Setext Title\n===\n", "Setext Title")]
    [InlineData("---\ntitle: front\n---\n# After Front Matter", "After Front Matter")]
    [InlineData("Setext Two\n---\n", "Setext Two")]
    [InlineData("###### Only H6\n", "Only H6")]
    [InlineData("## Intro\n\n# Main\n", "Intro")]
    [InlineData("no heading\n", "note")]
    [InlineData("#\n", "note")]
    public void AtAnyLevel_IsTheFirstHeading_OrTheFileName(string text, string expected) =>
        Assert.Equal(expected, NoteTitle.For(text, @"C:\notes\note.md", NoteTitle.LowestHeadingLevel));

    [Theory]
    [InlineData("#### Deep\n\n## Shallow\n\n# Top\n", 3, "Shallow")]
    [InlineData("#### Deep\n\n## Shallow\n\n# Top\n", 1, "Top")]
    [InlineData("### Three\n", 3, "Three")]
    [InlineData("#### Deep\n", 3, "note")]
    public void SkipsHeadingsBelowTheLowestTitleLevel(string text, int lowestTitleLevel, string expected) =>
        Assert.Equal(expected, NoteTitle.For(text, @"C:\notes\note.md", lowestTitleLevel));

    [Fact]
    public void WithoutAHeadingOrPath_IsUntitled() =>
        Assert.Equal(NoteTitle.Untitled, NoteTitle.For("text", null, NoteTitle.LowestHeadingLevel));
}

public sealed class RecentItemsTests
{
    [Fact]
    public void Add_PutsThePathFirst_WithoutDuplicates_UpToTheLimit()
    {
        var items = RecentItems.Add([@"C:\a.md", @"C:\b.md", @"C:\c.md"], @"c:\B.MD", limit: 3);
        Assert.Equal([@"c:\B.MD", @"C:\a.md", @"C:\c.md"], items);

        Assert.Equal([@"C:\d.md", @"C:\a.md"], RecentItems.Add([@"C:\a.md", @"C:\b.md"], @"C:\d.md", limit: 2));
        Assert.Equal([@"C:\d.md"], RecentItems.Add([@"C:\a.md"], @"C:\d.md", limit: 0));
    }

    [Fact]
    public void Remove_DropsThePathInAnyCase() =>
        Assert.Equal([@"C:\a.md"], RecentItems.Remove([@"C:\a.md", @"C:\b.md"], @"c:\B.md"));
}

public sealed class FileNamesTests
{
    [Theory]
    [InlineData("Shopping List", "Shopping List.md")]
    [InlineData("What? A/B: test.", "What  A B  test.md")]
    [InlineData("???", "Untitled.md")]
    public void FromTitle_RemovesCharactersWindowsDoesNotAllow(string title, string expected) =>
        Assert.Equal(expected, FileNames.FromTitle(title));
}

public sealed class DroppedFileLinksTests
{
    [Fact]
    public void Links_AreRelativeToTheNotesFolder_WithSpacesAndParenthesesEncoded() =>
        Assert.Equal("[My (Report).pdf](../files/My%20%28Report%29.pdf)",
            DroppedFileLinks.For(@"C:\notes\ideas\note.md", @"C:\notes\files\My (Report).pdf"));

    [Fact]
    public void Images_UseImageSyntax_WithTheNameAsAltText() =>
        Assert.Equal("![photo](photo.PNG)", DroppedFileLinks.For(@"C:\notes\note.md", @"C:\notes\photo.PNG"));

    [Fact]
    public void AFileOnAnotherDrive_GetsAnAbsoluteFileLink() =>
        Assert.Equal("[a.txt](file:///D:/Files/a.txt)", DroppedFileLinks.For(@"C:\notes\note.md", @"D:\Files\a.txt"));

    [Fact]
    public void LinkText_EscapesBrackets() =>
        Assert.Equal(@"[a\[1\].txt](a[1].txt)", DroppedFileLinks.For(@"C:\notes\note.md", @"C:\notes\a[1].txt"));

    [Fact]
    public void SeveralFiles_GoOnePerLine() =>
        Assert.Equal("[a.txt](a.txt)\n[b%.txt](b%25.txt)", DroppedFileLinks.ForAll(@"C:\notes\note.md", [@"C:\notes\a.txt", @"C:\notes\b%.txt"]));

    [Theory]
    [InlineData("https://example.com/docs", "Example [Docs].url", @"[Example \[Docs\]](https://example.com/docs)")]
    [InlineData(" https://en.wikipedia.org/wiki/Bug_(insect) ", "Bug.URL", "[Bug](https://en.wikipedia.org/wiki/Bug_%28insect%29)")]
    [InlineData("https://example.com/a b<c>", "Page.url", "[Page](https://example.com/a%20b%3Cc%3E)")]
    [InlineData("https://example.com/report.pdf", "report.pdf", "[report.pdf](https://example.com/report.pdf)")]
    [InlineData("https://example.com/docs", null, "<https://example.com/docs>")]
    [InlineData("mailto:someone@example.com", " .url", "<mailto:someone@example.com>")]
    [InlineData("http://localhost:8765/page.html", "Drag test page.download", "[Drag test page](http://localhost:8765/page.html)")]
    public void WebAddresses_LinkWithTheShortcutsNameAsTitle(string address, string? droppedFileName, string expected) =>
        Assert.Equal(expected, DroppedFileLinks.ForWebAddress(address, droppedFileName));

    [Theory]
    [InlineData(" Read [more] ", "Page.download", @"[Read \[more\]](https://example.com/docs)")]
    [InlineData("   ", "Page.url", "[Page](https://example.com/docs)")]
    public void WebAddresses_PreferTheLinksText(string linkText, string droppedFileName, string expected) =>
        Assert.Equal(expected, DroppedFileLinks.ForWebAddress("https://example.com/docs", droppedFileName, linkText));

    [Theory]
    [InlineData("https://example.com/i/photo.jpg?size=2", "photo.jpg", null, "![photo](https://example.com/i/photo.jpg?size=2)")]
    [InlineData("https://example.com/i/image", "Sunset.PNG", null, "![Sunset](https://example.com/i/image)")]
    [InlineData("https://example.com/i/my%20photo.webp", null, null, "![my photo](https://example.com/i/my%20photo.webp)")]
    [InlineData("https://example.com/i/photo.png", "photo.png", "A photo", "![A photo](https://example.com/i/photo.png)")]
    public void WebImages_UseImageSyntax_PointingAtTheWebAddress(string address, string? droppedFileName, string? altText, string expected) =>
        Assert.Equal(expected, DroppedFileLinks.ForWebAddress(address, droppedFileName, altText));

    [Theory]
    [InlineData("ms-settings:display")]
    [InlineData("javascript:alert(1)")]
    [InlineData(@"C:\notes\a.txt")]
    [InlineData("not an address")]
    public void OtherAddresses_AreDeclined(string address) =>
        Assert.Null(DroppedFileLinks.ForWebAddress(address, "a.url"));
}

public sealed class SaveSchedulerTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 9, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void NothingIsDue_UntilAnEdit()
    {
        var scheduler = new SaveScheduler(TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(60));

        Assert.Null(scheduler.DueAt);
        Assert.False(scheduler.IsDue(Start));
    }

    [Fact]
    public void APauseAsLongAsTheDelay_MakesItDue()
    {
        var scheduler = new SaveScheduler(TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(60));
        scheduler.Edited(Start);
        scheduler.Edited(Start.AddMilliseconds(500));

        Assert.Equal(Start.AddMilliseconds(1500), scheduler.DueAt);
        Assert.False(scheduler.IsDue(Start.AddMilliseconds(1400)));
        Assert.True(scheduler.IsDue(Start.AddMilliseconds(1500)));
    }

    [Fact]
    public void UninterruptedTyping_IsDueAtTheMaximumInterval()
    {
        var scheduler = new SaveScheduler(TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(3));
        for (var milliseconds = 0; milliseconds <= 2800; milliseconds += 400)
        {
            scheduler.Edited(Start.AddMilliseconds(milliseconds));
        }

        Assert.Equal(Start.AddSeconds(3), scheduler.DueAt);
    }

    [Fact]
    public void Writing_ClearsIt_AndConfigureChangesTheTimes()
    {
        var scheduler = new SaveScheduler(TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(60));
        scheduler.Edited(Start);
        scheduler.Written();
        Assert.Null(scheduler.DueAt);

        scheduler.Configure(TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(10));
        scheduler.Edited(Start);
        Assert.Equal(Start.AddSeconds(5), scheduler.DueAt);
        Assert.Equal(TimeSpan.FromSeconds(10), scheduler.MaximumInterval);
    }
}
