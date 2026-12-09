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
}
