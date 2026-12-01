using Bugadillo.Core.Markdown;

namespace Bugadillo.Core.Tests.Markdown;

public sealed class TextEditTests
{
    [Fact]
    public void Between_IdenticalText_ReturnsNull()
    {
        Assert.Null(TextEdit.Between("same", "same"));
    }

    [Theory]
    [InlineData("abcdef", "abXYef")]
    [InlineData("abc", "abcdef")]
    [InlineData("abcdef", "abc")]
    [InlineData("", "new")]
    [InlineData("old", "")]
    [InlineData("aaa", "aaaa")]
    public void Between_ProducesEditThatTransformsOriginalIntoUpdated(string original, string updated)
    {
        var edit = TextEdit.Between(original, updated);

        Assert.NotNull(edit);
        Assert.Equal(updated, edit.ApplyTo(original));
    }

    [Fact]
    public void Between_CoversOnlyTheChangedSpan()
    {
        var edit = TextEdit.Between("start [^2] end", "start [^1] end");

        Assert.Equal(new TextEdit(8, 9, "1"), edit);
    }

    [Fact]
    public void Between_KeepsCursor()
    {
        Assert.Equal(4, TextEdit.Between("a", "b", cursor: 4)!.Cursor);
    }
}
