using Bugadillo.Core.Files;
using Bugadillo.Tests.Fakes;
using Microsoft.Extensions.Logging.Abstractions;

namespace Bugadillo.Core.Tests.Files;

public sealed class NoteFilesTests : IDisposable
{
    private readonly TemporaryFolder folder = new();

    public void Dispose() => folder.Dispose();

    private void Write(string name, string text = "")
    {
        Directory.CreateDirectory(Path.GetDirectoryName(folder.File(name))!);
        File.WriteAllText(folder.File(name), text);
    }

    [Fact]
    public void Notes_AreMarkdownFiles_OutsideDotFolders()
    {
        Write("a.md");
        Write("b.markdown");
        Write("c.txt");
        Write("Work/d.MD");
        Write(".bdproj/e.md");
        Write("Work/.git/f.md");

        var found = NoteFiles.In(folder.Path).Select(path => Path.GetRelativePath(folder.Path, path)).Order();

        Assert.Equal(["a.md", "b.markdown", Path.Combine("Work", "d.MD")], found);
    }

    [Fact]
    public async Task NoteTexts_ReadOpenNotesFirst_ThenTheFile_AndNullWhenUnreadable()
    {
        using var harness = await WorkspaceHarness.CreateAsync();
        await harness.StartAsync();
        var texts = new NoteTexts(harness.OpenNotes, NullLogger<NoteTexts>.Instance);
        var open = await harness.OpenAsync(await harness.WriteNoteAsync("open.md", "# Saved"));
        WorkspaceHarness.Type(open, "# Typed");
        var closed = await harness.WriteNoteAsync("closed.md", "# On Disk\r\n");

        Assert.Equal("# Typed", await texts.ReadAsync(open.NotePath!));
        Assert.Equal("# On Disk\n", await texts.ReadAsync(closed));
        Assert.Null(await texts.ReadAsync(harness.Notes.File("missing.md")));
    }
}
