using Bugadillo.App.Hosting;
using Bugadillo.Core.Sessions;
using Microsoft.Extensions.Logging;

namespace Bugadillo.App;

public partial class App : Application
{
    // How long the session may take to be written when Windows ends the user's session, which waits for it.
    private static readonly TimeSpan SessionEndTimeout = TimeSpan.FromSeconds(4);

    private readonly ILogger<App> logger;
    private readonly AppWindows windows;

    public App(ILogger<App> logger, AppWindows windows, SessionRecorder recorder)
    {
        InitializeComponent();
        this.logger = logger;
        this.windows = windows;
        windows.SessionEnding += () => recorder.EndNow(SessionEndTimeout);
        AppDomain.CurrentDomain.ProcessExit += (_, _) => logger.LogInformation("Process exiting (process {ProcessId})", Environment.ProcessId);
#if WINDOWS
        var restartResult = Platforms.Windows.NativeWindows.RegisterRestart();
        if (restartResult != 0)
        {
            logger.LogWarning("Couldn't register to be relaunched after Windows restarts (HRESULT {Result:X8}).", restartResult);
        }
#endif
    }

    // The first window; later ones are opened by AppWindows.
    protected override Window CreateWindow(IActivationState? activationState) => windows.CreateFirst();
}
