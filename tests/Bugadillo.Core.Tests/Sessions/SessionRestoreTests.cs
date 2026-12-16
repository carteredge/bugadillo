using Bugadillo.Core.Sessions;
using Bugadillo.Core.Settings;
using Bugadillo.Core.Tabs;
using Bugadillo.Tests.Fakes;

namespace Bugadillo.Core.Tests.Sessions;

public sealed class SessionRestoreTests
{
    private static readonly SavedSession TwoWindows = new(
    [
        new SavedWindow(new SavedGroup([new SavedTab(TabKind.NewTab)], 0), 0),
        new SavedWindow(new SavedGroup([new SavedTab(TabKind.NewTab)], 0), 0),
    ]);

    [Fact]
    public void TheWindowsAreTakenOnce_FirstWindowFirst()
    {
        var restore = new SessionRestore(TwoWindows, reopenFiles: true);

        var windows = restore.TakeWindows();

        Assert.Equal(TwoWindows.Windows, windows);
        Assert.True(restore.IsFirst(windows[0]));
        Assert.False(restore.IsFirst(windows[1]));
        Assert.Empty(restore.TakeWindows());
        Assert.False(restore.AllWindowsDone.IsCompleted);
    }

    [Fact]
    public void EveryWindowReopened_CompletesTheRestore()
    {
        var restore = new SessionRestore(TwoWindows, reopenFiles: true);
        restore.TakeWindows();

        restore.WindowDone();
        Assert.False(restore.AllWindowsDone.IsCompleted);
        restore.WindowDone();

        Assert.True(restore.AllWindowsDone.IsCompleted);
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void WithTheSettingOff_OrNoSession_NothingReopens(bool reopenFiles, bool hasSession)
    {
        var restore = new SessionRestore(hasSession ? TwoWindows : null, reopenFiles);

        Assert.Empty(restore.TakeWindows());
        Assert.True(restore.AllWindowsDone.IsCompleted);
        Assert.False(restore.IsFirst(TwoWindows.Windows[0]));
    }

    [Fact]
    public void BeforeTheWindowsAreTaken_NoneIsFirst() =>
        Assert.False(new SessionRestore(TwoWindows, reopenFiles: true).IsFirst(TwoWindows.Windows[0]));

    [Fact]
    public void MissingFiles_AreListedOnce()
    {
        var restore = new SessionRestore(null, reopenFiles: true);

        restore.AddMissing(@"C:\Notes\a.md");
        restore.AddMissing(@"c:\notes\A.md");
        restore.AddMissing(@"C:\Notes\b.md");

        Assert.Equal([@"C:\Notes\a.md", @"C:\Notes\b.md"], restore.Missing);
    }

    [Theory]
    [InlineData(null, true, true)]
    [InlineData(null, false, false)]
    [InlineData("startup:\n  reopenFiles: false\n", true, false)]
    [InlineData("startup:\n  reopenFiles: true\n", false, true)]
    [InlineData("startup:\n  reopenFiles: sometimes\n", true, true)]
    public async Task ReopenFilesOnStart_IsTheProgramSetting_OrTheEnvironmentsDefault(string? programSettings, bool environmentDefault, bool expected)
    {
        using var folder = new TemporaryFolder();
        if (programSettings is not null)
        {
            await File.WriteAllTextAsync(folder.File("settings.yaml"), programSettings);
        }

        var userData = await UserData.LoadAsync(folder.Path);

        Assert.Equal(expected, SessionRestore.ReopenFiles(userData, new SessionSettings { ReopenFiles = environmentDefault }));
    }

    [Fact]
    public async Task WindowsTakeTurns()
    {
        var restore = new SessionRestore(null, reopenFiles: true);
        await restore.WaitTurnAsync();

        var second = restore.WaitTurnAsync();
        Assert.False(second.IsCompleted);
        restore.EndTurn();

        await second;
        restore.EndTurn();
    }
}
