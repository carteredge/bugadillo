using Bugadillo.Core.Hosting;

namespace Bugadillo.App.Hosting;

// The app's one window. Closing it first asks ConfirmClose (unsaved changes); the close is cancelled while the
// question is open and repeated once it's answered yes.
public sealed class MauiWindowHost : IWindowHost
{
    private Window? window;
    private bool closeConfirmed;

    public event Action? Deactivated;

    public Func<Task<bool>>? ConfirmClose { get; set; }

    public IntPtr Handle { get; private set; }

    public void SetTitle(string title) => MainThread.BeginInvokeOnMainThread(() =>
    {
        if (window is not null)
        {
            window.Title = title;
        }
    });

    public void Attach(Window mauiWindow)
    {
        window = mauiWindow;
        window.Deactivated += (_, _) => Deactivated?.Invoke();
#if WINDOWS
        window.HandlerChanged += (_, _) =>
        {
            if (window.Handler?.PlatformView is Microsoft.UI.Xaml.Window platformWindow)
            {
                Handle = WinRT.Interop.WindowNative.GetWindowHandle(platformWindow);
                platformWindow.AppWindow.Closing += OnClosing;
            }
        };
#endif
    }

#if WINDOWS
    private void OnClosing(Microsoft.UI.Windowing.AppWindow sender, Microsoft.UI.Windowing.AppWindowClosingEventArgs args)
    {
        if (closeConfirmed || ConfirmClose is null)
        {
            return;
        }

        args.Cancel = true;
        MainThread.BeginInvokeOnMainThread(async () =>
        {
            if (await ConfirmClose())
            {
                closeConfirmed = true;
                Application.Current?.Quit();
            }
        });
    }
#endif
}
