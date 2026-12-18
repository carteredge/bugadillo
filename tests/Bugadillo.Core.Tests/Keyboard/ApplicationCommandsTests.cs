using Bugadillo.Core.Display;
using Bugadillo.Core.Hosting;
using Bugadillo.Core.Keyboard;

namespace Bugadillo.Core.Tests.Keyboard;

public sealed class ApplicationCommandsTests
{
    private sealed class RecordingLifetime : IApplicationLifetime
    {
        public bool Exited { get; private set; }

        public void Exit() => Exited = true;
    }

    private readonly DocumentZoom zoom = new(new ZoomSettings());
    private readonly WindowLayout layout = new();
    private readonly RecordingLifetime lifetime = new();

    private ApplicationCommands CreateCommands() => new(zoom, layout, lifetime);

    [Theory]
    [InlineData(Commands.ZoomIn, 110)]
    [InlineData(Commands.ZoomOut, 90)]
    [InlineData(Commands.ZoomReset, 100)]
    public void Run_ZoomCommands_ChangeTheZoom(string command, int percent)
    {
        Assert.True(CreateCommands().Run(command));
        Assert.Equal(percent, zoom.Percent);
    }

    [Fact]
    public void Run_TheExplorerToggles_HideTheExplorer_AndShowAllFiles()
    {
        Assert.True(CreateCommands().Run(Commands.ToggleExplorer));
        Assert.True(CreateCommands().Run(Commands.ToggleShowAllFiles));

        Assert.False(layout.ExplorerVisible);
        Assert.True(layout.ShowAllFiles);
    }

    [Fact]
    public void Run_ToggleStatusBar_HidesAndShowsIt()
    {
        Assert.True(CreateCommands().Run(Commands.ToggleStatusBar));
        Assert.False(layout.StatusBarVisible);

        CreateCommands().Run(Commands.ToggleStatusBar);
        Assert.True(layout.StatusBarVisible);
    }

    [Fact]
    public void Run_Exit_ExitsTheApplication()
    {
        Assert.True(CreateCommands().Run(Commands.Exit));
        Assert.True(lifetime.Exited);
    }

    [Fact]
    public void Run_UnknownCommand_ReturnsFalse() =>
        Assert.False(CreateCommands().Run(Commands.Undo));
}
