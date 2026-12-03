using Bugadillo.Core.Display;
using Bugadillo.Core.Keyboard;

namespace Bugadillo.Core.Tests.Keyboard;

public sealed class ApplicationCommandsTests
{
    [Theory]
    [InlineData(Commands.ZoomIn, 110)]
    [InlineData(Commands.ZoomOut, 90)]
    [InlineData(Commands.ZoomReset, 100)]
    public void Run_ZoomCommands_ChangeTheZoom(string command, int percent)
    {
        var zoom = new DocumentZoom(new ZoomSettings());

        Assert.True(new ApplicationCommands(zoom).Run(command));
        Assert.Equal(percent, zoom.Percent);
    }

    [Fact]
    public void Run_UnknownCommand_ReturnsFalse() =>
        Assert.False(new ApplicationCommands(new DocumentZoom(new ZoomSettings())).Run(Commands.Undo));
}
