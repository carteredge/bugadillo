using Bugadillo.Core.Display;

namespace Bugadillo.Core.Tests.Display;

public sealed class DocumentZoomTests
{
    private static DocumentZoom ZoomWith(int minimum = 50, int maximum = 300, int step = 10) =>
        new(new ZoomSettings { MinimumPercent = minimum, MaximumPercent = maximum, StepPercent = step });

    [Fact]
    public void StartsAtOneHundredPercent()
    {
        var zoom = ZoomWith();

        Assert.Equal(100, zoom.Percent);
        Assert.Equal(1.0, zoom.Scale);
    }

    [Fact]
    public void ZoomInAndOut_MoveBySteps()
    {
        var zoom = ZoomWith(step: 25);

        zoom.ZoomIn();
        Assert.Equal(125, zoom.Percent);
        Assert.Equal(1.25, zoom.Scale);

        zoom.ZoomOut();
        zoom.ZoomOut();
        Assert.Equal(75, zoom.Percent);
    }

    [Fact]
    public void Zoom_StaysWithinLimits()
    {
        var zoom = ZoomWith(minimum: 80, maximum: 120, step: 30);

        zoom.ZoomIn();
        zoom.ZoomIn();
        Assert.Equal(120, zoom.Percent);

        zoom.ZoomOut();
        zoom.ZoomOut();
        zoom.ZoomOut();
        Assert.Equal(80, zoom.Percent);
    }

    [Fact]
    public void Reset_ReturnsToOneHundredPercent()
    {
        var zoom = ZoomWith();
        zoom.ZoomIn();

        zoom.Reset();

        Assert.Equal(100, zoom.Percent);
    }

    [Fact]
    public void Changed_IsRaisedOnlyWhenThePercentChanges()
    {
        var zoom = ZoomWith(maximum: 100);
        var changes = 0;
        zoom.Changed += () => changes++;

        zoom.ZoomIn();
        zoom.Reset();
        zoom.ZoomOut();

        Assert.Equal(1, changes);
    }

    [Theory]
    [InlineData(50, 300, 0)]
    [InlineData(0, 300, 10)]
    [InlineData(110, 300, 10)]
    [InlineData(50, 90, 10)]
    public void InvalidSettings_ReportAnErrorAndUseTheDefaults(int minimum, int maximum, int step)
    {
        var settings = new ZoomSettings { MinimumPercent = minimum, MaximumPercent = maximum, StepPercent = step };
        var zoom = new DocumentZoom(settings);

        zoom.ZoomIn();

        Assert.NotNull(settings.ValidationError);
        Assert.Equal(110, zoom.Percent);
    }

    [Fact]
    public void DefaultSettings_AreValid() =>
        Assert.Null(new ZoomSettings().ValidationError);
}
