using Bugadillo.App.Hosting;
using Microsoft.Extensions.Logging;

namespace Bugadillo.App;

public partial class App : Application
{
    private readonly ILogger<App> logger;
    private readonly MauiWindowHost windowHost;

    public App(ILogger<App> logger, MauiWindowHost windowHost)
    {
        InitializeComponent();
        this.logger = logger;
        this.windowHost = windowHost;
        AppDomain.CurrentDomain.ProcessExit += (_, _) => LogLifecycle("Process exiting");
    }

    protected override Window CreateWindow(IActivationState? activationState)
    {
        var window = new Window(new MainPage()) { Title = "Bugadillo" };
        windowHost.Attach(window);
        window.Created += (_, _) => LogLifecycle("Window opened");
        window.Destroying += (_, _) => LogLifecycle("Window closed");
        return window;
    }

    private void LogLifecycle(string lifecycleEvent) =>
        logger.LogInformation("{LifecycleEvent} (process {ProcessId})", lifecycleEvent, Environment.ProcessId);
}
