using Bugadillo.Core.Hosting;

namespace Bugadillo.App.Hosting;

// One of the app's windows. Closing it first asks ConfirmClose (unsaved changes); the close is canceled while the
// question is open and repeated once it's answered yes. Once Windows is ending the user's session nothing is asked,
// since the session and recovery copies are already written (see AppWindows). A window reopened from the session is
// put back where it was when its native window is created.
public sealed class MauiWindowHost : IWindowHost
{
    private bool closeConfirmed;
    private bool isClosed;
    private bool isSessionEnding;
    private WindowFrame? startFrame;
    private string? startDesktopId;
#if WINDOWS
    private Platforms.Windows.NativeWindows.SubclassProcedure? sessionEndListener;
#endif

    public event Action? Activated;

    public event Action? Deactivated;

    public event Action? Closed;

    // Windows asked whether the user's session may end: it's shutting down, restarting, or signing out.
    public event Action? SessionEnding;

    public Func<Task<bool>>? ConfirmClose { get; set; }

    public Window? Window { get; private set; }

    public IntPtr Handle { get; private set; }

#if WINDOWS
    public WindowFrame? Frame => Platforms.Windows.NativeWindows.ReadFrame(Handle);

    public string? DesktopId => Platforms.Windows.NativeWindows.ReadDesktopId(Handle);
#else
    public WindowFrame? Frame => null;

    public string? DesktopId => null;
#endif

    public void SetTitle(string title) => MainThread.BeginInvokeOnMainThread(() =>
    {
        if (Window is not null)
        {
            Window.Title = title;
        }
    });

    public void BringToFront() => MainThread.BeginInvokeOnMainThread(() =>
    {
        if (Window is not null)
        {
            Application.Current?.ActivateWindow(Window);
        }
    });

    // Where the window opens, from the session; applied once the native window exists.
    public void StartAt(WindowFrame? frame, string? desktopId)
    {
        startFrame = frame;
        startDesktopId = desktopId;
    }

    public void Attach(Window mauiWindow)
    {
        Window = mauiWindow;
        Window.Activated += (_, _) => Activated?.Invoke();
        Window.Deactivated += (_, _) => Deactivated?.Invoke();
        Window.Destroying += (_, _) => RaiseClosed();
#if WINDOWS
        Window.Destroying += (_, _) =>
        {
            if (sessionEndListener is not null)
            {
                Platforms.Windows.NativeWindows.StopListeningForSessionEnd(Handle, sessionEndListener);
                sessionEndListener = null;
            }
        };
        Window.HandlerChanged += (_, _) =>
        {
            if (Window.Handler?.PlatformView is not Microsoft.UI.Xaml.Window platformWindow || Handle != IntPtr.Zero)
            {
                return;
            }

            Handle = WinRT.Interop.WindowNative.GetWindowHandle(platformWindow);
            platformWindow.AppWindow.Closing += OnClosing;
            sessionEndListener = Platforms.Windows.NativeWindows.ListenForSessionEnd(Handle, OnSessionEnding);
            PutBack();
        };
#endif
    }

#if WINDOWS
    private void PutBack()
    {
        if (startFrame is { } frame)
        {
            Platforms.Windows.NativeWindows.ApplyFrame(Handle, frame);
        }

        if (startDesktopId is { } desktopId)
        {
            Platforms.Windows.NativeWindows.MoveToDesktop(Handle, desktopId);
        }
    }

    private void OnSessionEnding()
    {
        isSessionEnding = true;
        SessionEnding?.Invoke();
    }

    private void OnClosing(Microsoft.UI.Windowing.AppWindow sender, Microsoft.UI.Windowing.AppWindowClosingEventArgs args)
    {
        if (closeConfirmed || isSessionEnding || ConfirmClose is null)
        {
            return;
        }

        args.Cancel = true;
        MainThread.BeginInvokeOnMainThread(async () =>
        {
            if (await ConfirmClose() && Window is not null)
            {
                closeConfirmed = true;
                RaiseClosed();
                Application.Current?.CloseWindow(Window);
            }
        });
    }
#endif

    private void RaiseClosed()
    {
        if (!isClosed)
        {
            isClosed = true;
            Closed?.Invoke();
        }
    }
}
