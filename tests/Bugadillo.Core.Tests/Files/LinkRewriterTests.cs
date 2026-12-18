using Bugadillo.Core.Documents;
using Bugadillo.Core.Files;
using Bugadillo.Core.Markdown;

namespace Bugadillo.Core.Tests.Files;

public sealed class LinkRewriterTests
{
    private const string Root = @"C:\Project";

    private static string In(string relative) => Path.Combine(Root, relative);

    private static PathMove Move(string from, string to) => new(In(from), In(to));

    [Theory]
    [InlineData("[A](a.md)", "[A](b.md)")]
    [InlineData("[A](a.md#part-two)", "[A](b.md#part-two)")]
    [InlineData("![pic](a.md)", "![pic](b.md)")]
    [InlineData("[A](<a.md>)", "[A](<b.md>)")]
    [InlineData("[A][ref]\n\n[ref]: a.md", "[A][ref]\n\n[ref]: b.md")]
    [InlineData("[A](./a.md) and [A again](a.md)", "[A](b.md) and [A again](b.md)")]
    [InlineData("`[A](a.md)` and\n\n    [A](a.md)", "`[A](a.md)` and\n\n    [A](a.md)")]
    [InlineData("[web](https://example.com/a.md) [here](#a) <https://example.com>", "[web](https://example.com/a.md) [here](#a) <https://example.com>")]
    [InlineData("[other](c.md)", "[other](c.md)")]
    public void LinksToAMovedFile_PointToItsNewName(string text, string expected) =>
        Assert.Equal(expected, LinkRewriter.Rewrite(text, In("note.md"), In("note.md"), [Move("a.md", "b.md")]));

    [Fact]
    public void LinksIntoAMovedFolder_FollowIt_AndNamesAreEncoded() =>
        Assert.Equal(
            "[A](New%20Name/sub/a.md) [img](file:///C:/Project/New%20Name/p.png)",
            LinkRewriter.Rewrite("[A](Old/sub/a.md) [img](file:///C:/Project/Old/p.png)", In("note.md"), In("note.md"), [Move("Old", "New Name")]));

    [Fact]
    public void AMovedNote_WorksItsRelativeLinksOutFromItsNewFolder_LeavingAbsoluteOnes()
    {
        var text = "[sibling](a.md) [moved too](b.md) [far](file:///D:/x.md) [self](#top)";

        var rewritten = LinkRewriter.Rewrite(text, In("note.md"), In(@"Sub\note.md"), [Move("note.md", @"Sub\note.md"), Move("b.md", @"Sub\b.md")]);

        Assert.Equal("[sibling](../a.md) [moved too](b.md) [far](file:///D:/x.md) [self](#top)", rewritten);
    }

    [Fact]
    public void NothingToChange_MakesNoEdits() =>
        Assert.Empty(LinkRewriter.Edits("[A](a.md)", In("note.md"), In("note.md"), [Move("z.md", "y.md")]));

    [Fact]
    public void Moved_FollowsAFileOrFolder_AndLeavesOtherPaths()
    {
        PathMove[] moves = [Move("a.md", "b.md"), Move("Old", "New")];

        Assert.Equal(In("b.md"), LinkRewriter.Moved(In("a.md"), moves));
        Assert.Equal(In(@"New\x\y.md"), LinkRewriter.Moved(In(@"Old\x\y.md"), moves));
        Assert.Equal(In("Older.md"), LinkRewriter.Moved(In("Older.md"), moves));
    }

    [Fact]
    public void HostEdits_ReachTheSharedText_AsUnsavedChanges()
    {
        var text = new SharedText("[A](a.md) and [A](a.md)");
        bool? dirty = null;
        text.Edited += isDirty => dirty = isDirty;

        text.Edit(LinkRewriter.Edits(text.Text, In("note.md"), In("note.md"), [Move("a.md", "bb.md")]));
        text.Edit([]);

        Assert.Equal("[A](bb.md) and [A](bb.md)", text.Text);
        Assert.Equal(1, text.Version);
        Assert.True(dirty);
        Assert.Equal("[A](bb.md) and [A](bb.md)", ChangeSetJson.Apply("[A](a.md) and [A](a.md)", text.Pull(0).Single().Changes));
    }

    [Fact]
    public void ChangeSets_CoverTheTextBeforeBetweenAndAfterEdits() =>
        Assert.Equal("xAyBz\nw", ChangeSetJson.Apply("x1y2z", ChangeSetJson.Edit(5, [new TextEdit(1, 2, "A"), new TextEdit(3, 4, "B"), new TextEdit(5, 5, "\nw")])));
}
