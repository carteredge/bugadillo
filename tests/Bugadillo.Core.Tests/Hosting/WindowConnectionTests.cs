using Bugadillo.Core.Hosting;
using Bugadillo.Tests.Fakes;

namespace Bugadillo.Core.Tests.Hosting;

public sealed class WindowConnectionTests
{
    private readonly FakeWindowHost host = new();
    private readonly FakeFileDrops drops = new();
    private readonly WindowConnection connection = new();

    [Fact]
    public void ATitleSetBeforeConnecting_IsPassedOn_AndLaterOnesGoStraightThrough()
    {
        connection.SetTitle("First");
        connection.Connect(new WindowStart(host, drops));
        Assert.Equal("First", host.Title);

        connection.SetTitle("Second");
        Assert.Equal("Second", host.Title);
    }

    [Fact]
    public void WhereTheWindowIs_IsReadFromTheHost_OnceConnected()
    {
        host.Frame = new WindowFrame(1, 2, 3, 4, IsMaximized: true);
        host.DesktopId = "desktop";
        Assert.Equal((null, null), (connection.Frame, connection.DesktopId));

        connection.Connect(new WindowStart(host, drops));

        Assert.Equal((host.Frame, "desktop"), (connection.Frame, connection.DesktopId));
    }

    [Fact]
    public void TheWindowsEvents_ReachTheConnectionsListeners()
    {
        var events = new List<string>();
        connection.Activated += () => events.Add("activated");
        connection.Deactivated += () => events.Add("deactivated");
        connection.Closed += () => events.Add("closed");
        connection.Dropped += paths => events.Add(string.Join(",", paths));
        connection.Connect(new WindowStart(host, drops));

        host.Activate();
        host.Deactivate();
        drops.Drop("a.png", "b.pdf");
        host.Close();

        Assert.Equal(["activated", "deactivated", "a.png,b.pdf", "closed"], events);
    }

    [Fact]
    public async Task ClosingTheWindow_AsksTheConnectionsConfirmClose_OrGoesAheadWithoutOne()
    {
        connection.Connect(new WindowStart(host, drops));
        Assert.True(await host.ConfirmClose!());

        connection.ConfirmClose = () => Task.FromResult(false);
        Assert.False(await host.ConfirmClose!());
    }

    [Fact]
    public void ConnectingAgain_IsIgnored()
    {
        var other = new FakeWindowHost();
        connection.Connect(new WindowStart(host, drops));
        connection.Connect(new WindowStart(other, drops));

        connection.SetTitle("Title");

        Assert.Equal("Title", host.Title);
        Assert.Null(other.ConfirmClose);
    }
}
