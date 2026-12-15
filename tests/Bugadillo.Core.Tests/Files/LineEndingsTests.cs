using Bugadillo.Core.Files;

namespace Bugadillo.Core.Tests.Files;

public sealed class LineEndingsTests
{
    [Theory]
    [InlineData("one line", DetectedLineEndings.None)]
    [InlineData("a\nb\n", DetectedLineEndings.Lf)]
    [InlineData("a\r\nb\r\n", DetectedLineEndings.CrLf)]
    [InlineData("a\r\nb\nc", DetectedLineEndings.Mixed)]
    [InlineData("\na", DetectedLineEndings.Lf)]
    public void Detect_NamesWhatTheTextUses(string text, DetectedLineEndings expected) =>
        Assert.Equal(expected, LineEndings.Detect(text));

    [Fact]
    public void ToLf_ConvertsCrLfAndLoneCr() =>
        Assert.Equal("a\nb\nc\n", LineEndings.ToLf("a\r\nb\rc\n"));

    [Fact]
    public void Apply_WritesTheChosenEnding()
    {
        Assert.Equal("a\r\nb", LineEndings.Apply("a\nb", LineEnding.CrLf));
        Assert.Equal("a\nb", LineEndings.Apply("a\nb", LineEnding.Lf));
    }

    [Theory]
    [InlineData(DetectedLineEndings.Lf, LineEnding.Lf)]
    [InlineData(DetectedLineEndings.CrLf, LineEnding.CrLf)]
    [InlineData(DetectedLineEndings.Mixed, null)]
    [InlineData(DetectedLineEndings.None, null)]
    public void AsSingle_IsNullUnlessOneKindIsUsed(DetectedLineEndings detected, LineEnding? expected) =>
        Assert.Equal(expected, LineEndings.AsSingle(detected));
}
