using System.Text;
using Bugadillo.Core.Files;
using Bugadillo.Tests.Fakes;

namespace Bugadillo.Core.Tests.Files;

public sealed class TextFileTests : IDisposable
{
    private readonly TemporaryFolder folder = new();

    [Fact]
    public async Task Read_GivesLfText_AndReportsTheFile()
    {
        var path = folder.File("note.md");
        await File.WriteAllBytesAsync(path, [0xEF, 0xBB, 0xBF, .. Encoding.UTF8.GetBytes("é\r\nb")]);

        var content = await TextFile.ReadAsync(path);

        Assert.Equal("é\nb", content.Text);
        Assert.Equal(DetectedLineEndings.CrLf, content.LineEndings);
        Assert.True(content.HasByteOrderMark);
        Assert.True(content.IsValidUtf8);
    }

    [Fact]
    public void Decode_MarksInvalidUtf8_AndReplacesWhatItCantRead()
    {
        var content = TextFile.Decode([(byte)'a', 0xE9, (byte)'b']);

        Assert.False(content.IsValidUtf8);
        Assert.Equal("a�b", content.Text);
        Assert.False(content.HasByteOrderMark);
    }

    [Fact]
    public async Task Write_UsesTheEndingAndByteOrderMark_AndLeavesNoTemporaryFile()
    {
        var path = folder.File("note.md");
        await File.WriteAllTextAsync(path, "old");

        await TextFile.WriteAsync(path, "a\nb", LineEnding.CrLf, byteOrderMark: true);

        Assert.Equal([0xEF, 0xBB, 0xBF, (byte)'a', (byte)'\r', (byte)'\n', (byte)'b'], await File.ReadAllBytesAsync(path));
        Assert.Equal(["note.md"], Directory.GetFiles(folder.Path).Select(Path.GetFileName));
    }

    [Fact]
    public async Task Write_IntoAMissingFolder_FailsWithoutLeavingAnything()
    {
        var path = Path.Combine(folder.Path, "missing", "note.md");

        await Assert.ThrowsAnyAsync<IOException>(() => TextFile.WriteAsync(path, "a", LineEnding.Lf, byteOrderMark: false));

        Assert.False(Directory.Exists(Path.Combine(folder.Path, "missing")));
    }

    public void Dispose() => folder.Dispose();
}
