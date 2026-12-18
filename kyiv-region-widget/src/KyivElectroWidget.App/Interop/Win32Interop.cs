using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;

namespace KyivElectroWidget.App.Interop;

internal static class Win32Interop
{
    public const int GWL_EXSTYLE = -20;
    public const long WS_EX_TOOLWINDOW = 0x00000080L;
    public const long WS_EX_APPWINDOW = 0x00040000L;
    public const long WS_EX_NOACTIVATE = 0x08000000L;

    public static readonly IntPtr HWND_TOPMOST = new(-1);

    public const uint SWP_NOSIZE = 0x0001;
    public const uint SWP_NOMOVE = 0x0002;
    public const uint SWP_NOACTIVATE = 0x0010;

    public const uint MONITOR_DEFAULTTONEAREST = 0x00000002;

    [StructLayout(LayoutKind.Sequential)]
    public struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;

        public int Width => Right - Left;
        public int Height => Bottom - Top;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    public struct MONITORINFO
    {
        public int cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public uint dwFlags;
    }

    public enum QUERY_USER_NOTIFICATION_STATE
    {
        QUNS_NOT_PRESENT = 1,
        QUNS_BUSY = 2,
        QUNS_RUNNING_D3D_FULL_SCREEN = 3,
        QUNS_PRESENTATION_MODE = 4,
        QUNS_ACCEPTS_NOTIFICATIONS = 5,
        QUNS_QUIET_TIME = 6,
        QUNS_APP = 7
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern IntPtr FindWindow(string? lpClassName, string? lpWindowName);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern IntPtr FindWindowEx(
        IntPtr hWndParent,
        IntPtr hWndChildAfter,
        string? lpszClass,
        string? lpszWindow);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

    [DllImport("user32.dll")]
    public static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    public static extern IntPtr GetDesktopWindow();

    [DllImport("user32.dll")]
    public static extern IntPtr GetShellWindow();

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool IsWindowVisible(IntPtr hWnd);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

    [DllImport("user32.dll")]
    public static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool SetWindowPos(
        IntPtr hWnd,
        IntPtr hWndInsertAfter,
        int X,
        int Y,
        int cx,
        int cy,
        uint uFlags);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW", SetLastError = true)]
    private static extern IntPtr GetWindowLongPtr64(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongW", SetLastError = true)]
    private static extern int GetWindowLong32(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW", SetLastError = true)]
    private static extern IntPtr SetWindowLongPtr64(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongW", SetLastError = true)]
    private static extern int SetWindowLong32(IntPtr hWnd, int nIndex, int dwNewLong);

    [DllImport("shell32.dll")]
    public static extern int SHQueryUserNotificationState(out QUERY_USER_NOTIFICATION_STATE pquns);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool DestroyIcon(IntPtr hIcon);

    public static long GetWindowLongPtr(IntPtr hWnd, int nIndex) =>
        IntPtr.Size == 8
            ? GetWindowLongPtr64(hWnd, nIndex).ToInt64()
            : GetWindowLong32(hWnd, nIndex);

    public static void SetWindowLongPtr(IntPtr hWnd, int nIndex, long newValue)
    {
        if (IntPtr.Size == 8)
            SetWindowLongPtr64(hWnd, nIndex, new IntPtr(newValue));
        else
            SetWindowLong32(hWnd, nIndex, unchecked((int)newValue));
    }

    public static void ApplyToolWindowStyle(Window window, bool noActivate = false)
    {
        IntPtr hwnd = new WindowInteropHelper(window).Handle;
        if (hwnd == IntPtr.Zero)
            return;

        long exStyle = GetWindowLongPtr(hwnd, GWL_EXSTYLE);
        exStyle |= WS_EX_TOOLWINDOW;
        exStyle &= ~WS_EX_APPWINDOW;
        if (noActivate)
            exStyle |= WS_EX_NOACTIVATE;

        SetWindowLongPtr(hwnd, GWL_EXSTYLE, exStyle);
    }

    public static void EnsureTopmostAboveTaskbar(Window window)
    {
        IntPtr hwnd = new WindowInteropHelper(window).Handle;
        if (hwnd == IntPtr.Zero)
            return;

        SetWindowPos(hwnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
    }

    public static bool TryGetPrimaryTaskbarRect(out IntPtr taskbarHwnd, out RECT rect)
    {
        taskbarHwnd = FindWindow("Shell_TrayWnd", null);
        if (taskbarHwnd != IntPtr.Zero && GetWindowRect(taskbarHwnd, out rect) && rect.Width > 0 && rect.Height > 0)
        {
            return true;
        }

        rect = default;
        return false;
    }

    public static bool TryGetTrayNotifyRect(IntPtr taskbarHwnd, out RECT notifyRect)
    {
        if (taskbarHwnd != IntPtr.Zero)
        {
            IntPtr notifyHwnd = FindWindowEx(taskbarHwnd, IntPtr.Zero, "TrayNotifyWnd", null);
            if (notifyHwnd != IntPtr.Zero && GetWindowRect(notifyHwnd, out notifyRect) && notifyRect.Width > 0)
            {
                return true;
            }
        }

        notifyRect = default;
        return false;
    }

    public static bool TryGetVisibleWindowRectByTitle(string windowTitle, IntPtr excludeHwnd, out RECT rect)
    {
        IntPtr hwnd = FindWindow(null, windowTitle);
        if (hwnd != IntPtr.Zero && hwnd != excludeHwnd && IsWindowVisible(hwnd) && GetWindowRect(hwnd, out rect))
        {
            return true;
        }

        rect = default;
        return false;
    }

    /// <summary>
    /// Returns <c>true</c> on Windows 11 when taskbar icons are centered (leaving the left side of the taskbar free),
    /// and <c>false</c> on Windows 10 or Windows 11 with left-aligned Start button (where the free area is just left of <c>TrayNotifyWnd</c>).
    /// </summary>
    public static bool IsWindows11CenteredTaskbar()
    {
        if (Environment.OSVersion.Version.Build < 22000)
            return false; // Windows 10 always places Start button on the left

        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", writable: false);
            if (key?.GetValue("TaskbarAl") is int alignment)
            {
                return alignment != 0; // 1 = Center (default Win11), 0 = Left
            }
        }
        catch
        {
            // Default to centered on Windows 11
        }

        return true;
    }

    public static Rect ConvertPhysicalToDip(Visual visual, RECT physicalRect)
    {
        var source = PresentationSource.FromVisual(visual);
        if (source?.CompositionTarget is not null)
        {
            Matrix transform = source.CompositionTarget.TransformFromDevice;
            System.Windows.Point topLeft = transform.Transform(new System.Windows.Point(physicalRect.Left, physicalRect.Top));
            System.Windows.Point bottomRight = transform.Transform(new System.Windows.Point(physicalRect.Right, physicalRect.Bottom));
            return new Rect(topLeft, bottomRight);
        }

        var dpi = VisualTreeHelper.GetDpi(visual);
        double scaleX = dpi.DpiScaleX > 0 ? dpi.DpiScaleX : 1.0;
        double scaleY = dpi.DpiScaleY > 0 ? dpi.DpiScaleY : 1.0;

        return new Rect(
            physicalRect.Left / scaleX,
            physicalRect.Top / scaleY,
            physicalRect.Width / scaleX,
            physicalRect.Height / scaleY);
    }

    public static string GetWindowClassName(IntPtr hWnd)
    {
        if (hWnd == IntPtr.Zero)
            return string.Empty;

        var sb = new StringBuilder(256);
        int len = GetClassName(hWnd, sb, sb.Capacity);
        return len > 0 ? sb.ToString() : string.Empty;
    }

    public static bool IsFullscreenWindowActive(IntPtr taskbarHwnd, params IntPtr[] ownWindowHandles)
    {
        if (SHQueryUserNotificationState(out var state) == 0 &&
            state == QUERY_USER_NOTIFICATION_STATE.QUNS_RUNNING_D3D_FULL_SCREEN)
        {
            return true;
        }

        IntPtr foreground = GetForegroundWindow();
        if (foreground == IntPtr.Zero ||
            foreground == GetDesktopWindow() ||
            foreground == GetShellWindow() ||
            !IsWindowVisible(foreground))
        {
            return false;
        }

        foreach (IntPtr own in ownWindowHandles)
        {
            if (own != IntPtr.Zero && foreground == own)
                return false;
        }

        string className = GetWindowClassName(foreground);
        if (className is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd" or "Windows.UI.Core.CoreWindow")
        {
            return false;
        }

        IntPtr fgMonitor = MonitorFromWindow(foreground, MONITOR_DEFAULTTONEAREST);
        if (fgMonitor == IntPtr.Zero)
            return false;

        if (taskbarHwnd != IntPtr.Zero)
        {
            IntPtr taskbarMonitor = MonitorFromWindow(taskbarHwnd, MONITOR_DEFAULTTONEAREST);
            if (taskbarMonitor != IntPtr.Zero && taskbarMonitor != fgMonitor)
                return false;
        }

        if (!GetWindowRect(foreground, out RECT fgRect))
            return false;

        var monitorInfo = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
        if (!GetMonitorInfo(fgMonitor, ref monitorInfo))
            return false;

        RECT screen = monitorInfo.rcMonitor;
        return fgRect.Left <= screen.Left &&
               fgRect.Top <= screen.Top &&
               fgRect.Right >= screen.Right &&
               fgRect.Bottom >= screen.Bottom;
    }
}
