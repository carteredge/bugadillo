using Bugadillo.Core.Files;
using Bugadillo.Tests.Fakes;

namespace Bugadillo.Core.Tests.Files;

public sealed class NoteLinksTests : IDisposable
{
    private readonly TemporaryFolder folder = new();

    private string NotePath => folder.File("note.md");

    private string Create(string relativePath)
    {
        var path = Path.GetFullPath(folder.File(relativePath));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, "");
        return path;
    }

    [Theory]
    [InlineData("https://example.com/a?b=c#d", "https://example.com/a?b=c#d")]
    [InlineData("HTTP://Example.com", "http://example.com/")]
    [InlineData("mailto:me@example.com", "mailto:me@example.com")]
    [InlineData("<https://example.com>", "https://example.com/")]
    public void WebAndMailLinks_AreWeb(string link, string expected)
    {
        Assert.Equal(new LinkTarget(LinkKind.Web, expected), NoteLinks.Resolve(NotePath, link));
    }

    [Theory]
    [InlineData("ms-settings:privacy")]
    [InlineData("javascript:alert(1)")]
    [InlineData("ftp://example.com/file")]
    [InlineData("   ")]
    public void OtherSchemesAndEmptyLinks_AreUnsupported(string link)
    {
        Assert.Equal(LinkKind.Unsupported, NoteLinks.Resolve(NotePath, link).Kind);
    }

    [Fact]
    public void AHeadingLink_NamesTheHeading_Decoded()
    {
        Assert.Equal(new LinkTarget(LinkKind.Heading, NotePath, "café menu"), NoteLinks.Resolve(NotePath, "#caf%C3%A9%20menu"));
        Assert.Equal(new LinkTarget(LinkKind.Heading, "", "top"), NoteLinks.Resolve(null, "#top"));
    }

    [Fact]
    public void RelativeLinks_AreRelativeToTheNotesFolder_AndClassifiedByWhatTheyAre()
    {
        var note = Create("sub/other note.md");
        var file = Create("sub/report.pdf");
        var program = Create("tools/setup.EXE");

        Assert.Equal(new LinkTarget(LinkKind.Note, note, "part-two"), NoteLinks.Resolve(NotePath, "sub/other%20note.md#part-two"));
        Assert.Equal(new LinkTarget(LinkKind.Note, note), NoteLinks.Resolve(NotePath, "<sub/other note.md>"));
        Assert.Equal(new LinkTarget(LinkKind.File, file), NoteLinks.Resolve(NotePath, "./sub/../sub/report.pdf"));
        Assert.Equal(new LinkTarget(LinkKind.Program, program), NoteLinks.Resolve(NotePath, "tools/setup.EXE"));
        Assert.Equal(new LinkTarget(LinkKind.Folder, folder.File("sub")), NoteLinks.Resolve(NotePath, "sub"));
        Assert.Equal(new LinkTarget(LinkKind.Missing, folder.File("gone.md")), NoteLinks.Resolve(NotePath, "gone.md"));
    }

    [Fact]
    public void FileLinksAndAbsolutePaths_AreLocal()
    {
        var note = Create("deep/a.md");
        var uri = new Uri(note).AbsoluteUri;

        Assert.Equal(new LinkTarget(LinkKind.Note, note, "x"), NoteLinks.Resolve(NotePath, uri + "#x"));
        Assert.Equal(new LinkTarget(LinkKind.Note, note), NoteLinks.Resolve(null, note));
    }

    [Fact]
    public void RelativeLinksInAnUntitledNote_NeedTheNoteSaved()
    {
        Assert.Equal(new LinkTarget(LinkKind.NeedsSavedNote, "a.md"), NoteLinks.Resolve(null, "a.md"));
    }

    [Fact]
    public void LocalPath_IsTheFullPath_ForLocalLinksOnly()
    {
        Assert.Equal(folder.File("images\\a b.png"), NoteLinks.LocalPath(NotePath, "images/a%20b.png"));
        Assert.Equal(@"D:\pictures\c.png", NoteLinks.LocalPath(NotePath, "file:///D:/pictures/c.png"));
        Assert.Null(NoteLinks.LocalPath(NotePath, "https://example.com/a.png"));
        Assert.Null(NoteLinks.LocalPath(NotePath, "#heading"));
        Assert.Null(NoteLinks.LocalPath(NotePath, ""));
        Assert.Null(NoteLinks.LocalPath(null, "a.png"));
    }

    [Fact]
    public void ImageExtensions_MatchTheImagesServed()
    {
        Assert.True(NoteLinks.IsImage("A.PNG"));
        Assert.False(NoteLinks.IsImage("a.md"));
        Assert.All(NoteLinks.ImageExtensions, extension => Assert.StartsWith("image/", LocalImages.ContentType("x" + extension)));
    }

    public void Dispose() => folder.Dispose();
}
