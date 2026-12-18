using System.Text;
using Bugadillo.Core.Sessions;
using Bugadillo.Core.Tabs;
using Bugadillo.Tests.Fakes;
using static Bugadillo.Tests.Fakes.WorkspaceHarness;

namespace Bugadillo.Core.Tests.Tabs;

public sealed class SoftTabsTests : IAsyncLifetime
{
    private WorkspaceHarness harness = null!;
    private string a = null!;
    private string b = null!;
    private string c = null!;

    private Workspace Workspace => harness.Workspace;

    private (string Title, bool IsSoft)[] Tabs => Workspace.ActiveGroup.Tabs.Select(tab => (tab.Title, tab.IsSoft)).ToArray();

    public async Task InitializeAsync()
    {
        harness = await WorkspaceHarness.CreateAsync();
        harness.Restore.TakeWindows();
        await harness.StartAsync();
        a = await WriteAsync("a.md");
        b = await WriteAsync("b.md");
        c = await WriteAsync("c.md");
    }

    public Task DisposeAsync()
    {
        harness.Dispose();
        return Task.CompletedTask;
    }

    private async Task<string> WriteAsync(string name)
    {
        var path = harness.Notes.File(name);
        await File.WriteAllTextAsync(path, "text", new UTF8Encoding(false));
        return path;
    }

    [Fact]
    public async Task ASingleClick_SoftOpensInPlaceOfTheNewTabPage_AndTheNextReusesTheTab()
    {
        await Workspace.OpenFromExplorerAsync(a, soft: true);
        Assert.Equal([("a", true)], Tabs);
        Assert.True(Workspace.ActiveTab!.LeavesFocus);
        var first = harness.Note;

        await Workspace.OpenFromExplorerAsync(b, soft: true);

        Assert.Equal([("b", true)], Tabs);
        Assert.Equal(0, harness.OpenNotes.HolderCount(first));
        Assert.Equal("b", Workspace.ActiveTab!.Title);
    }

    [Fact]
    public async Task ASoftOpenedTab_ComesAfterTheActiveTab_AndANoteAlreadyShownIsSwitchedTo()
    {
        await Workspace.OpenAsync(a);
        await Workspace.OpenAsync(b);
        Workspace.Activate(Workspace.ActiveGroup.Tabs[0]);

        await Workspace.OpenFromExplorerAsync(c, soft: true);
        Assert.Equal([("a", false), ("c", true), ("b", false)], Tabs);

        await Workspace.OpenFromExplorerAsync(b, soft: true);
        Assert.Equal([("a", false), ("c", true), ("b", false)], Tabs);
        Assert.Equal("b", Workspace.ActiveTab!.Title);
        Assert.True(Workspace.ActiveTab.LeavesFocus);
        Workspace.ActiveTab.LeavesFocus = false;

        await Workspace.OpenFromExplorerAsync(b, soft: true);
        Assert.False(Workspace.ActiveTab.LeavesFocus);
    }

    [Fact]
    public async Task EditingDoubleClickingPinningOrOpeningAgain_KeepsTheTab()
    {
        await Workspace.OpenFromExplorerAsync(a, soft: true);
        Type(harness.Note, "edited");
        Assert.Equal([("a", false)], Tabs);

        await Workspace.OpenFromExplorerAsync(b, soft: true);
        Workspace.Keep(Workspace.ActiveTab!);
        Workspace.Keep(Workspace.ActiveTab!);
        Assert.Equal([("a", false), ("b", false)], Tabs);

        await Workspace.OpenFromExplorerAsync(c, soft: true);
        Workspace.SetPinned(Workspace.ActiveTab!, true);
        Assert.False(Workspace.ActiveTab!.IsSoft);

        Workspace.SetPinned(Workspace.ActiveTab!, false);
        await Workspace.OpenFromExplorerAsync(harness.Notes.File("missing.md"), soft: true);
        Assert.Equal(3, Tabs.Length);
        await Workspace.CloseAsync(Workspace.ActiveTab!);
        await Workspace.OpenFromExplorerAsync(c, soft: true);
        await Workspace.OpenFromExplorerAsync(c);
        Assert.False(Workspace.ActiveTab!.IsSoft);
    }

    [Fact]
    public async Task ASoftOpenedTab_IsRecorded_AndComesBackSoft()
    {
        await Workspace.OpenAsync(a);
        await Workspace.OpenFromExplorerAsync(b, soft: true);

        await harness.Recorder.SaveAsync();

        var session = (await harness.SessionFile.ReadAsync()).Session!;
        Assert.Equal([false, true], ((SavedGroup)session.Windows.Single().Layout).Tabs.Select(tab => tab.IsSoft));
        using var reopened = await WorkspaceHarness.CreateAsync(session: session);
        await reopened.StartAsync(restored: reopened.Restore.TakeWindows()[0]);
        Assert.Equal([false, true], reopened.Workspace.ActiveGroup.Tabs.Select(tab => tab.IsSoft));
    }
}
