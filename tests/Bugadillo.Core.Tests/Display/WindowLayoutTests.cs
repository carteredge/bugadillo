using Bugadillo.Core.Display;

namespace Bugadillo.Core.Tests.Display;

public sealed class WindowLayoutTests
{
    [Fact]
    public void StatusBar_IsShownByDefault() =>
        Assert.True(new WindowLayout().StatusBarVisible);

    [Fact]
    public void ToggleStatusBar_RaisesChanged()
    {
        var layout = new WindowLayout();
        var changes = 0;
        layout.Changed += () => changes++;

        layout.ToggleStatusBar();

        Assert.False(layout.StatusBarVisible);
        Assert.Equal(1, changes);
    }

    [Fact]
    public void SetStatusBarVisible_RaisesChangedOnlyForAChange()
    {
        var layout = new WindowLayout();
        var changes = 0;
        layout.Changed += () => changes++;

        layout.SetStatusBarVisible(true);
        layout.SetStatusBarVisible(false);

        Assert.False(layout.StatusBarVisible);
        Assert.Equal(1, changes);
    }
}

public sealed class DocumentZoomSetPercentTests
{
    [Fact]
    public void SetPercent_KeepsWithinTheLimits()
    {
        var zoom = new DocumentZoom(new ZoomSettings());

        zoom.SetPercent(1000);
        Assert.Equal(300, zoom.Percent);

        zoom.SetPercent(10);
        Assert.Equal(50, zoom.Percent);
    }
}
