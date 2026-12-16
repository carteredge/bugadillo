using System.Runtime.InteropServices;
using Bugadillo.Core.Hosting;

namespace Bugadillo.App.Platforms.Windows;

// The Win32 calls behind the session: a window's placement (its bounds and whether it's maximized), its virtual
// desktop, hearing that Windows is ending the user's session, and asking Windows to relaunch the app after a
// restart. See docs/design.md, "Session restore".
internal static class NativeWindows
{
    public const int QueryEndSessionMessage = 0x0011;

    private const int ShowNormal = 1;
    private const int ShowMinimized = 2;
    private const int ShowMaximized = 3;
    private const int RestoreToMaximized = 0x0002;
    private const int MonitorDefaultToNull = 0;
    private const int MonitorDefaultToPrimary = 1;
    private const int RestartNoCrash = 1;
    private const int RestartNoHang = 2;
    private const int RestartNoPatch = 4;
    private static readonly Guid VirtualDesktopManagerClass = new("aa509086-5ca9-4c25-8f95-589d3c07b48a");

    // The bounds a maximized or minimized window returns to, and whether it's maximized (or was, before being
    // minimized). Null if the window can't be read.
    public static WindowFrame? ReadFrame(IntPtr handle)
    {
        var placement = new Placement { Length = Marshal.SizeOf<Placement>() };
        if (handle == IntPtr.Zero || !GetWindowPlacement(handle, ref placement))
        {
            return null;
        }

        var bounds = placement.NormalPosition;
        var isMaximized = placement.ShowCommand == ShowMaximized ||
            (placement.ShowCommand == ShowMinimized && (placement.Flags & RestoreToMaximized) != 0);
        return new WindowFrame(bounds.Left, bounds.Top, bounds.Right - bounds.Left, bounds.Bottom - bounds.Top, isMaximized);
    }

    // Puts a window where a frame says. Bounds that are on no screen now, such as on a monitor that's been
    // disconnected, are moved to the main screen's top left corner, shrunk to fit it if needed.
    public static void ApplyFrame(IntPtr handle, WindowFrame frame)
    {
        var bounds = new Rect(frame.Left, frame.Top, frame.Left + frame.Width, frame.Top + frame.Height);
        if (!IsOnAScreen(bounds))
        {
            bounds = OnMainScreen(frame.Width, frame.Height);
        }

        var placement = new Placement
        {
            Length = Marshal.SizeOf<Placement>(),
            ShowCommand = frame.IsMaximized ? ShowMaximized : ShowNormal,
            MinPosition = new PointValue(-1, -1),
            MaxPosition = new PointValue(-1, -1),
            NormalPosition = bounds,
        };
        SetWindowPlacement(handle, ref placement);
    }

    // Null when virtual desktops can't be read, as on a system without them.
    public static string? ReadDesktopId(IntPtr handle)
    {
        if (handle == IntPtr.Zero || DesktopManager() is not { } manager)
        {
            return null;
        }

        return manager.GetWindowDesktopId(handle, out var desktop) == 0 && desktop != Guid.Empty ? desktop.ToString("D") : null;
    }

    // A desktop that no longer exists leaves the window where it is.
    public static void MoveToDesktop(IntPtr handle, string desktopId)
    {
        if (Guid.TryParse(desktopId, out var desktop) && DesktopManager() is { } manager)
        {
            manager.MoveWindowToDesktop(handle, ref desktop);
        }
    }

    // Windows relaunches the app after it restarts, for users who let Windows restart their apps, but not after a
    // crash, a hang, or an update. Returns the HRESULT.
    public static int RegisterRestart() => RegisterApplicationRestart(null, RestartNoCrash | RestartNoHang | RestartNoPatch);

    // Calls `heard` when the window is asked whether the user's session may end, then lets the message go on. The
    // returned delegate must be kept alive as long as the window.
    public static SubclassProcedure ListenForSessionEnd(IntPtr handle, Action heard)
    {
        SubclassProcedure procedure = (window, message, wParam, lParam, id, data) =>
        {
            if (message == QueryEndSessionMessage)
            {
                heard();
            }

            return DefSubclassProc(window, message, wParam, lParam);
        };
        SetWindowSubclass(handle, procedure, 1, IntPtr.Zero);
        return procedure;
    }

    public static void StopListeningForSessionEnd(IntPtr handle, SubclassProcedure procedure) => RemoveWindowSubclass(handle, procedure, 1);

    private static bool IsOnAScreen(Rect workspaceBounds)
    {
        var (offsetX, offsetY) = WorkspaceOffset();
        var screenBounds = new Rect(workspaceBounds.Left + offsetX, workspaceBounds.Top + offsetY, workspaceBounds.Right + offsetX, workspaceBounds.Bottom + offsetY);
        return MonitorFromRect(ref screenBounds, MonitorDefaultToNull) != IntPtr.Zero;
    }

    // Placements are in workspace coordinates, which start at the main screen's work area (they differ from screen
    // coordinates when the taskbar is at the top or left).
    private static Rect OnMainScreen(int width, int height)
    {
        var work = MainScreen().Work;
        return new Rect(0, 0, Math.Min(width, work.Right - work.Left), Math.Min(height, work.Bottom - work.Top));
    }

    private static (int X, int Y) WorkspaceOffset()
    {
        var screen = MainScreen();
        return (screen.Work.Left - screen.Monitor.Left, screen.Work.Top - screen.Monitor.Top);
    }

    private static MonitorInformation MainScreen()
    {
        var origin = new PointValue(0, 0);
        var information = new MonitorInformation { Size = Marshal.SizeOf<MonitorInformation>() };
        GetMonitorInfo(MonitorFromPoint(origin, MonitorDefaultToPrimary), ref information);
        return information;
    }

    private static IVirtualDesktopManager? DesktopManager()
    {
        try
        {
            return Type.GetTypeFromCLSID(VirtualDesktopManagerClass) is { } type ? Activator.CreateInstance(type) as IVirtualDesktopManager : null;
        }
        catch (COMException)
        {
            return null;
        }
    }

    public delegate IntPtr SubclassProcedure(IntPtr window, int message, IntPtr wParam, IntPtr lParam, IntPtr id, IntPtr data);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowPlacement(IntPtr window, ref Placement placement);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPlacement(IntPtr window, ref Placement placement);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromRect(ref Rect rect, int flags);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromPoint(PointValue point, int flags);

    [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInformation information);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern int RegisterApplicationRestart(string? commandLine, int flags);

    [DllImport("comctl32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowSubclass(IntPtr window, SubclassProcedure procedure, nuint id, IntPtr data);

    [DllImport("comctl32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RemoveWindowSubclass(IntPtr window, SubclassProcedure procedure, nuint id);

    [DllImport("comctl32.dll")]
    private static extern IntPtr DefSubclassProc(IntPtr window, int message, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    private record struct PointValue(int X, int Y);

    [StructLayout(LayoutKind.Sequential)]
    private record struct Rect(int Left, int Top, int Right, int Bottom);

    [StructLayout(LayoutKind.Sequential)]
    private struct Placement
    {
        public int Length;
        public int Flags;
        public int ShowCommand;
        public PointValue MinPosition;
        public PointValue MaxPosition;
        public Rect NormalPosition;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInformation
    {
        public int Size;
        public Rect Monitor;
        public Rect Work;
        public int Flags;
    }

    [ComImport]
    [Guid("a5cd92ff-29be-454c-8d04-d82879fb3f1b")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IVirtualDesktopManager
    {
        [PreserveSig]
        int IsWindowOnCurrentVirtualDesktop(IntPtr window, out int isOnCurrent);

        [PreserveSig]
        int GetWindowDesktopId(IntPtr window, out Guid desktop);

        [PreserveSig]
        int MoveWindowToDesktop(IntPtr window, ref Guid desktop);
    }
}
