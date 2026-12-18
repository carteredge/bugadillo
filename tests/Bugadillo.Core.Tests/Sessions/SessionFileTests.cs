using Bugadillo.Core.Hosting;
using Bugadillo.Core.Sessions;
using Bugadillo.Core.Tabs;
using Bugadillo.Tests.Fakes;

namespace Bugadillo.Core.Tests.Sessions;

public sealed class SessionFileTests : IDisposable
{
    private readonly TemporaryFolder folder = new();

    private SessionFile File => SessionFile.In(folder.Path);

    public void Dispose() => folder.Dispose();

    private static SavedSession TwoWindows() => new(
    [
        new SavedWindow(
            new SavedSplit(SplitOrientation.Row,
            [
                new SavedGroup([new SavedTab(TabKind.Note, @"C:\notes\a.md", "copy-a", IsPinned: true, new TabPlacement(3, 5, 10, IsPreview: true, 42.5))], 0),
                new SavedGroup([new SavedTab(TabKind.NewTab), new SavedTab(TabKind.ProjectSettings, @"C:\notes\a.md")], 1),
            ], [0.25, 0.75]),
            ActiveGroup: 1,
            new WindowFrame(10, 20, 800, 600, IsMaximized: true),
            "desktop-1"),
        new SavedWindow(new SavedGroup([new SavedTab(TabKind.Note, RecoveryId: "untitled")], 0), 0),
    ]);

    [Fact]
    public async Task ASessionIsWrittenAndReadBack_WithItsLayoutTabsAndWindows()
    {
        await File.WriteAsync(TwoWindows());

        var read = await File.ReadAsync();

        Assert.Null(read.Error);
        var first = read.Session!.Windows[0];
        var split = Assert.IsType<SavedSplit>(first.Layout);
        Assert.Equal(SplitOrientation.Row, split.Orientation);
        Assert.Equal([0.25, 0.75], split.Sizes);
        var note = Assert.Single(Assert.IsType<SavedGroup>(split.Children[0]).Tabs);
        Assert.Equal(new SavedTab(TabKind.Note, @"C:\notes\a.md", "copy-a", true, new TabPlacement(3, 5, 10, true, 42.5)), note);
        var second = Assert.IsType<SavedGroup>(split.Children[1]);
        Assert.Equal(1, second.ActiveTab);
        Assert.Equal([TabKind.NewTab, TabKind.ProjectSettings], second.Tabs.Select(tab => tab.Kind));
        Assert.Equal((1, new WindowFrame(10, 20, 800, 600, true), "desktop-1"), (first.ActiveGroup, first.Frame, first.DesktopId));
        var untitled = Assert.Single(Assert.IsType<SavedGroup>(read.Session.Windows[1].Layout).Tabs);
        Assert.Equal(new SavedTab(TabKind.Note, RecoveryId: "untitled"), untitled);
        Assert.Null(read.Session.Windows[1].Frame);
    }

    [Fact]
    public async Task TheFileIsReadableJson_InCamelCase_WithoutEmptyValues()
    {
        await File.WriteAsync(new SavedSession([new SavedWindow(new SavedGroup([new SavedTab(TabKind.NewTab)], 0), 0)]));

        var text = await System.IO.File.ReadAllTextAsync(File.Path);

        Assert.Contains("\"type\": \"group\"", text);
        Assert.Contains("\"kind\": \"newTab\"", text);
        Assert.DoesNotContain("null", text);
        Assert.DoesNotContain("\r", text);
    }

    [Fact]
    public async Task NoFile_IsNoSessionAndNoError()
    {
        var read = await File.ReadAsync();

        Assert.Equal(new SessionReadResult(null, null), read);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("{\"windows\": [{\"layout\": {\"type\": \"circle\"}}]}")]
    [InlineData("null")]
    [InlineData("{}")]
    public async Task AFileThatCantBeUnderstood_IsNoSession(string text)
    {
        await System.IO.File.WriteAllTextAsync(File.Path, text);

        var read = await File.ReadAsync();

        Assert.Null(read.Session);
        if (text is not "null" and not "{}")
        {
            Assert.Contains(File.Path, read.Error);
        }
    }

    [Fact]
    public async Task AFileThatCantBeOpened_IsNoSession_WithTheReason()
    {
        await File.WriteAsync(TwoWindows());
        await using var locked = new FileStream(File.Path, FileMode.Open, FileAccess.Read, FileShare.None);

        var read = await File.ReadAsync();

        Assert.Null(read.Session);
        Assert.Contains("couldn't be read", read.Error);
    }

    [Fact]
    public async Task TheSameSession_IsntWrittenAgain_ButAChangedOneIs()
    {
        var file = File;
        await file.WriteAsync(TwoWindows());
        System.IO.File.Delete(file.Path);

        await file.WriteAsync(TwoWindows());
        Assert.False(System.IO.File.Exists(file.Path));

        await file.WriteAsync(new SavedSession([]));
        Assert.True(System.IO.File.Exists(file.Path));
    }

    [Fact]
    public async Task ASessionReadBack_IsntWrittenAgainUnchanged()
    {
        await File.WriteAsync(TwoWindows());
        var file = File;
        var read = await file.ReadAsync();
        System.IO.File.Delete(file.Path);

        await file.WriteAsync(read.Session!);

        Assert.False(System.IO.File.Exists(file.Path));
    }
}
