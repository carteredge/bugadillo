using Bugadillo.Core.Documents;
using Bugadillo.Core.Files;
using Bugadillo.Core.Markdown;
using Bugadillo.Tests.Fakes;
using Microsoft.Extensions.Logging.Abstractions;

namespace Bugadillo.Core.Tests.Files;

public sealed class BrokenLinksTests : IDisposable
{
    private readonly TemporaryFolder folder = new();
    private readonly WorkspaceHarness harness = WorkspaceHarness.CreateAsync().GetAwaiter().GetResult();
    private readonly BrokenLinks links;

    public BrokenLinksTests()
    {
        links = new BrokenLinks(new NoteTexts(harness.OpenNotes, NullLogger<NoteTexts>.Instance));
        Directory.CreateDirectory(folder.File("Work"));
        File.WriteAllText(folder.File("Work/meeting.md"), "# Meeting\n\n## Agenda\n");
        File.WriteAllText(folder.File("photo.png"), "");
    }

    public void Dispose()
    {
        harness.Dispose();
        folder.Dispose();
    }

    private string NotePath => folder.File("note.md");

    private async Task<IEnumerable<string>> BrokenAsync(string text, string? notePath = "") =>
        (await links.FindAsync(notePath == "" ? NotePath : notePath, text)).Select(range => text[range.Start..range.End]);

    [Fact]
    public async Task LinksToMissingFiles_AreBroken()
    {
        const string text = "[ok](Work/meeting.md), [gone](Work/gone.md), ![pic](photo.png), ![lost](lost.png), [folder](Work), [web](https://example.com)";

        Assert.Equal(["[gone](Work/gone.md)", "![lost](lost.png)"], await BrokenAsync(text));
    }

    [Fact]
    public async Task LinksToMissingHeadings_AreBroken_InOtherNotesAndThisOne()
    {
        const string text = "# Top\n\n[a](Work/meeting.md#agenda) [b](Work/meeting.md#nope) [c](#top) [d](#missing) [e](Work/meeting.md#AGENDA)";

        Assert.Equal(["[b](Work/meeting.md#nope)", "[d](#missing)"], await BrokenAsync(text));
    }

    [Fact]
    public async Task AnOpenNotesUnsavedHeadings_Count()
    {
        await harness.StartAsync();
        var open = await harness.OpenAsync(await harness.WriteNoteAsync("other.md", "# Old"));
        WorkspaceHarness.Type(open, "# New");
        var notePath = harness.Notes.File("note.md");

        var broken = await links.FindAsync(notePath, "[x](other.md#new) [y](other.md#old)");

        Assert.Equal([new TextRange(18, 35)], broken);
    }

    [Fact]
    public async Task ReferenceLinks_AreMarkedAtTheirDefinition()
    {
        const string text = "[x][gone] and [y][ok]\n\n[gone]: missing.md\n[ok]: Work/meeting.md\n";

        Assert.Equal(["missing.md"], await BrokenAsync(text));
    }

    [Fact]
    public async Task LinksInCode_AndInUntitledNotes_AreNotChecked()
    {
        Assert.Empty(await BrokenAsync("`[x](gone.md)`\n\n    [y](gone.md)\n"));
        Assert.Empty(await BrokenAsync("[x](gone.md)", notePath: null));
        Assert.Equal(["[here](#nowhere)"], await BrokenAsync("[here](#nowhere)", notePath: null));
    }
}
