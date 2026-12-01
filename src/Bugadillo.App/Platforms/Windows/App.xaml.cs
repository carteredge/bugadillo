using Bugadillo.Core.Logging;

namespace Bugadillo.App.WinUI;

public partial class App : MauiWinUIApplication
{
    public App()
    {
        InitializeComponent();
        UnhandledException += OnUnhandledException;
    }

    protected override MauiApp CreateMauiApp() => MauiProgram.CreateMauiApp();

    private void OnUnhandledException(object sender, Microsoft.UI.Xaml.UnhandledExceptionEventArgs eventArgs)
    {
        var exceptionLogger = IPlatformApplication.Current?.Services.GetService<UnhandledExceptionLogger>();
        exceptionLogger?.LogUnhandled(eventArgs.Exception, "the Windows UI thread");
    }
}
