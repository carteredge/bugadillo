using Bugadillo.Core.Spelling;

namespace Bugadillo.Core.Tests.Spelling;

public sealed class NoteSpellcheckSettingTests
{
    [Theory]
    [InlineData("---\nspellcheck: false\n---\nBody", false)]
    [InlineData("---\ntitle: A\nSpellcheck: TRUE  # mine\n---\nBody", true)]
    [InlineData("---\ntitle: A\n---\nBody", null)]
    [InlineData("---\nnested:\n  spellcheck: false\n---\nBody", null)]
    [InlineData("---\nspellcheck: maybe\n---\nBody", null)]
    [InlineData("Body\n\nspellcheck: false", null)]
    [InlineData("", null)]
    public void Read_FindsATopLevelTrueOrFalseInTheFrontMatter(string text, bool? expected) =>
        Assert.Equal(expected, NoteSpellcheckSetting.Read(text));

    [Theory]
    [InlineData("Body", false, "---\nspellcheck: false\n---\nBody")]
    [InlineData("---\ntitle: A\n---\nBody", true, "---\ntitle: A\nspellcheck: true\n---\nBody")]
    [InlineData("---\nspellcheck: false\n---\nBody", true, "---\nspellcheck: true\n---\nBody")]
    [InlineData("---\nspellcheck: true\n---\nBody", true, "---\nspellcheck: true\n---\nBody")]
    public void Set_WritesTheValue_AddingFrontMatterWhenNeeded(string text, bool enabled, string expected)
    {
        var updated = NoteSpellcheckSetting.Set(text, enabled).ApplyTo(text);

        Assert.Equal(expected, updated);
        Assert.Equal(enabled, NoteSpellcheckSetting.Read(updated));
    }

    [Theory]
    [InlineData("---\ntitle: A\nspellcheck: false\ntags: b\n---\nBody", "---\ntitle: A\ntags: b\n---\nBody")]
    [InlineData("---\nspellcheck: false\n---\nBody", "Body")]
    [InlineData("---\nspellcheck: false\n---", "")]
    public void Remove_TakesOutTheLine_AndFrontMatterLeftEmpty(string text, string expected) =>
        Assert.Equal(expected, NoteSpellcheckSetting.Remove(text)!.ApplyTo(text));

    [Fact]
    public void Remove_WithoutASetting_DoesNothing() =>
        Assert.Null(NoteSpellcheckSetting.Remove("---\ntitle: A\n---\nBody"));
}
