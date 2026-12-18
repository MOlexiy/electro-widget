using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using KyivElectroWidget.Core.Models;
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
    private const uint EDD_GET_DEVICE_INTERFACE_NAME = 0x00000001;
    private const uint QDC_ONLY_ACTIVE_PATHS = 0x00000002;
    private const int DISPLAYCONFIG_DEVICE_INFO_GET_TARGET_NAME = 2;
    private const int MDT_EFFECTIVE_DPI = 0;

    public const int WH_KEYBOARD_LL = 13;
    public const int WH_MOUSE_LL = 14;

    public const int WM_NULL = 0x0000;
    public const int WM_ACTIVATE = 0x0006;
    public const int WM_ACTIVATEAPP = 0x001C;
    public const int WM_CANCELMODE = 0x001F;
    public const int WM_KEYDOWN = 0x0100;
    public const int WM_SYSKEYDOWN = 0x0104;
    public const int WM_LBUTTONDOWN = 0x0201;
    public const int WM_RBUTTONDOWN = 0x0204;
    public const int WM_MBUTTONDOWN = 0x0207;
    public const int WM_NCLBUTTONDOWN = 0x00A1;
    public const int WM_NCRBUTTONDOWN = 0x00A4;

    public const int VK_TAB = 0x09;
    public const int VK_ESCAPE = 0x1B;
    public const int VK_LWIN = 0x5B;
    public const int VK_RWIN = 0x5C;

    public delegate IntPtr LowLevelHookProc(int nCode, IntPtr wParam, IntPtr lParam);
    private delegate bool MonitorEnumProc(IntPtr hMonitor, IntPtr hdcMonitor, ref RECT lprcMonitor, IntPtr dwData);

    [StructLayout(LayoutKind.Sequential)]
    public struct POINT
    {
        public int X;
        public int Y;
    }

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

    [StructLayout(LayoutKind.Sequential)]
    public struct MSLLHOOKSTRUCT
    {
        public POINT pt;
        public uint mouseData;
        public uint flags;
        public uint time;
        public UIntPtr dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct KBDLLHOOKSTRUCT
    {
        public uint vkCode;
        public uint scanCode;
        public uint flags;
        public uint time;
        public UIntPtr dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    public struct MONITORINFO
    {
        public int cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public uint dwFlags;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct MONITORINFOEX
    {
        public int cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public uint dwFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string szDevice;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DISPLAY_DEVICE
    {
        public int cb;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string DeviceName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string DeviceString;
        public int StateFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string DeviceID;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string DeviceKey;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct LUID
    {
        public uint LowPart;
        public int HighPart;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DISPLAYCONFIG_RATIONAL
    {
        public uint Numerator;
        public uint Denominator;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DISPLAYCONFIG_PATH_SOURCE_INFO
    {
        public LUID adapterId;
        public uint id;
        public uint modeInfoIdx;
        public uint statusFlags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DISPLAYCONFIG_PATH_TARGET_INFO
    {
        public LUID adapterId;
        public uint id;
        public uint modeInfoIdx;
        public uint outputTechnology;
        public uint rotation;
        public uint scaling;
        public DISPLAYCONFIG_RATIONAL refreshRate;
        public uint scanLineOrdering;
        [MarshalAs(UnmanagedType.Bool)]
        public bool targetAvailable;
        public uint statusFlags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DISPLAYCONFIG_PATH_INFO
    {
        public DISPLAYCONFIG_PATH_SOURCE_INFO sourceInfo;
        public DISPLAYCONFIG_PATH_TARGET_INFO targetInfo;
        public uint flags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DISPLAYCONFIG_MODE_INFO
    {
        public uint infoType;
        public uint id;
        public LUID adapterId;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 48)]
        public byte[] modeBytes;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DISPLAYCONFIG_DEVICE_INFO_HEADER
    {
        public int type;
        public uint size;
        public LUID adapterId;
        public uint id;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DISPLAYCONFIG_TARGET_DEVICE_NAME
    {
        public DISPLAYCONFIG_DEVICE_INFO_HEADER header;
        public uint flags;
        public uint outputTechnology;
        public ushort edidManufactureId;
        public ushort edidProductCodeId;
        public uint connectorInstance;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)]
        public string monitorFriendlyDeviceName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string monitorDevicePath;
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

    public sealed record ResolvedMonitorInfo(
        DisplayMonitorDescriptor Descriptor,
        IntPtr HMonitor,
        RECT MonitorRect,
        RECT WorkRect,
        IntPtr TaskbarHwnd,
        RECT TaskbarRect,
        bool IsPrimaryTaskbar,
        double DpiScaleX,
        double DpiScaleY);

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

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFOEX lpmi);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumDisplayMonitors(
        IntPtr hdc,
        IntPtr lprcClip,
        MonitorEnumProc lpfnEnum,
        IntPtr dwData);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumDisplayDevices(
        string? lpDevice,
        uint iDevNum,
        ref DISPLAY_DEVICE lpDisplayDevice,
        uint dwFlags);

    [DllImport("shcore.dll")]
    private static extern int GetDpiForMonitor(IntPtr hmonitor, int dpiType, out uint dpiX, out uint dpiY);

    [DllImport("user32.dll")]
    private static extern int GetDisplayConfigBufferSizes(
        uint flags,
        out uint numPathArrayElements,
        out uint numModeInfoArrayElements);

    [DllImport("user32.dll")]
    private static extern int QueryDisplayConfig(
        uint flags,
        ref uint numPathArrayElements,
        [Out] DISPLAYCONFIG_PATH_INFO[] pathArray,
        ref uint numModeInfoArrayElements,
        [Out] DISPLAYCONFIG_MODE_INFO[] modeInfoArray,
        IntPtr currentTopologyId);

    [DllImport("user32.dll")]
    private static extern int DisplayConfigGetDeviceInfo(ref DISPLAYCONFIG_TARGET_DEVICE_NAME requestPacket);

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

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool PostMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    public static extern IntPtr SetWindowsHookEx(
        int idHook,
        LowLevelHookProc lpfn,
        IntPtr hMod,
        uint dwThreadId);

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool UnhookWindowsHookEx(IntPtr hhk);

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    public static extern IntPtr CallNextHookEx(
        IntPtr hhk,
        int nCode,
        IntPtr wParam,
        IntPtr lParam);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern IntPtr GetModuleHandle(string? lpModuleName);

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

    public static void MoveAndEnsureTopmost(IntPtr hwnd, int physicalX, int physicalY)
    {
        if (hwnd == IntPtr.Zero)
            return;

        if (GetWindowRect(hwnd, out var current) &&
            Math.Abs(current.Left - physicalX) <= 1 &&
            Math.Abs(current.Top - physicalY) <= 1)
        {
            SetWindowPos(hwnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
            return;
        }

        SetWindowPos(hwnd, HWND_TOPMOST, physicalX, physicalY, 0, 0, SWP_NOSIZE | SWP_NOACTIVATE);
    }

    public static void EnsureTopmostAboveTaskbar(Window window)
    {
        IntPtr hwnd = new WindowInteropHelper(window).Handle;
        if (hwnd == IntPtr.Zero)
            return;

        SetWindowPos(hwnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
    }

    public static IReadOnlyList<ResolvedMonitorInfo> GetActiveMonitors()
    {
        var friendlyNamesByPath = QueryFriendlyMonitorNames();
        var taskbarByMonitor = CollectTaskbarWindowsByMonitor();

        var rawMonitors = new List<(IntPtr HMonitor, MONITORINFOEX Info)>();
        EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr hMon, IntPtr _, ref RECT _, IntPtr _) =>
        {
            var mi = new MONITORINFOEX { cbSize = Marshal.SizeOf<MONITORINFOEX>() };
            if (GetMonitorInfo(hMon, ref mi))
            {
                rawMonitors.Add((hMon, mi));
            }
            return true;
        }, IntPtr.Zero);

        var results = new List<ResolvedMonitorInfo>(rawMonitors.Count);
        int displayIndex = 1;

        foreach (var (hMon, mi) in rawMonitors.OrderByDescending(m => (m.Info.dwFlags & 1) != 0).ThenBy(m => m.Info.rcMonitor.Left))
        {
            bool isPrimary = (mi.dwFlags & 1) != 0;
            string deviceName = mi.szDevice ?? string.Empty;

            var (persistentId, deviceString) = QueryMonitorDeviceIdentity(deviceName);
            if (string.IsNullOrWhiteSpace(persistentId))
            {
                persistentId = deviceName;
            }

            string friendlyName = ResolveFriendlyName(persistentId, deviceString, friendlyNamesByPath, displayIndex);
            var (scaleX, scaleY) = GetMonitorDpiScale(hMon);

            IntPtr taskbarHwnd = IntPtr.Zero;
            RECT taskbarRect;
            bool isPrimaryTaskbar = false;

            if (taskbarByMonitor.TryGetValue(hMon, out var foundTaskbar))
            {
                taskbarHwnd = foundTaskbar.Hwnd;
                taskbarRect = foundTaskbar.Rect;
                isPrimaryTaskbar = foundTaskbar.IsPrimary;
            }
            else
            {
                int fallbackBarH = (int)Math.Round((Environment.OSVersion.Version.Build >= 22000 ? 48.0 : 40.0) * scaleY);
                taskbarRect = new RECT
                {
                    Left = mi.rcMonitor.Left,
                    Top = mi.rcMonitor.Bottom - fallbackBarH,
                    Right = mi.rcMonitor.Right,
                    Bottom = mi.rcMonitor.Bottom
                };
            }

            var descriptor = new DisplayMonitorDescriptor(
                PersistentId: persistentId,
                DeviceName: deviceName,
                FriendlyName: friendlyName,
                IsPrimary: isPrimary,
                WidthPx: mi.rcMonitor.Width,
                HeightPx: mi.rcMonitor.Height);

            results.Add(new ResolvedMonitorInfo(
                Descriptor: descriptor,
                HMonitor: hMon,
                MonitorRect: mi.rcMonitor,
                WorkRect: mi.rcWork,
                TaskbarHwnd: taskbarHwnd,
                TaskbarRect: taskbarRect,
                IsPrimaryTaskbar: isPrimaryTaskbar,
                DpiScaleX: scaleX,
                DpiScaleY: scaleY));

            displayIndex++;
        }

        return results;
    }

    private static Dictionary<IntPtr, (IntPtr Hwnd, RECT Rect, bool IsPrimary)> CollectTaskbarWindowsByMonitor()
    {
        var map = new Dictionary<IntPtr, (IntPtr Hwnd, RECT Rect, bool IsPrimary)>();

        IntPtr primaryHwnd = FindWindow("Shell_TrayWnd", null);
        if (primaryHwnd != IntPtr.Zero && GetWindowRect(primaryHwnd, out var primaryRect) && primaryRect.Width > 0 && primaryRect.Height > 0)
        {
            IntPtr hMon = MonitorFromWindow(primaryHwnd, MONITOR_DEFAULTTONEAREST);
            if (hMon != IntPtr.Zero)
            {
                map[hMon] = (primaryHwnd, primaryRect, true);
            }
        }

        IntPtr secondaryHwnd = IntPtr.Zero;
        while ((secondaryHwnd = FindWindowEx(IntPtr.Zero, secondaryHwnd, "Shell_SecondaryTrayWnd", null)) != IntPtr.Zero)
        {
            if (IsWindowVisible(secondaryHwnd) &&
                GetWindowRect(secondaryHwnd, out var secRect) &&
                secRect.Width > 0 &&
                secRect.Height > 0)
            {
                IntPtr hMon = MonitorFromWindow(secondaryHwnd, MONITOR_DEFAULTTONEAREST);
                if (hMon != IntPtr.Zero && !map.ContainsKey(hMon))
                {
                    map[hMon] = (secondaryHwnd, secRect, false);
                }
            }
        }

        return map;
    }

    private static (string PersistentId, string DeviceString) QueryMonitorDeviceIdentity(string gdiDeviceName)
    {
        if (string.IsNullOrWhiteSpace(gdiDeviceName))
            return (string.Empty, string.Empty);

        var ddInterface = new DISPLAY_DEVICE { cb = Marshal.SizeOf<DISPLAY_DEVICE>() };
        if (EnumDisplayDevices(gdiDeviceName, 0, ref ddInterface, EDD_GET_DEVICE_INTERFACE_NAME) &&
            !string.IsNullOrWhiteSpace(ddInterface.DeviceID))
        {
            return (ddInterface.DeviceID, ddInterface.DeviceString ?? string.Empty);
        }

        var ddStandard = new DISPLAY_DEVICE { cb = Marshal.SizeOf<DISPLAY_DEVICE>() };
        if (EnumDisplayDevices(gdiDeviceName, 0, ref ddStandard, 0))
        {
            return (ddStandard.DeviceID ?? string.Empty, ddStandard.DeviceString ?? string.Empty);
        }

        return (string.Empty, string.Empty);
    }

    private static string ResolveFriendlyName(
        string persistentId,
        string deviceString,
        IReadOnlyDictionary<string, string> edidNamesByPath,
        int index)
    {
        if (!string.IsNullOrWhiteSpace(persistentId) &&
            edidNamesByPath.TryGetValue(persistentId, out string? edidName) &&
            !string.IsNullOrWhiteSpace(edidName))
        {
            return edidName.Trim();
        }

        if (!string.IsNullOrWhiteSpace(deviceString) &&
            !deviceString.Equals("Generic PnP Monitor", StringComparison.OrdinalIgnoreCase) &&
            !deviceString.Equals("Універсальний монітор PnP", StringComparison.OrdinalIgnoreCase))
        {
            return deviceString.Trim();
        }

        return $"Дисплей {index}";
    }

    private static Dictionary<string, string> QueryFriendlyMonitorNames()
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        try
        {
            if (GetDisplayConfigBufferSizes(QDC_ONLY_ACTIVE_PATHS, out uint pathCount, out uint modeCount) != 0 ||
                pathCount == 0)
            {
                return map;
            }

            var paths = new DISPLAYCONFIG_PATH_INFO[pathCount];
            var modes = new DISPLAYCONFIG_MODE_INFO[modeCount];

            if (QueryDisplayConfig(QDC_ONLY_ACTIVE_PATHS, ref pathCount, paths, ref modeCount, modes, IntPtr.Zero) != 0)
                return map;

            for (int i = 0; i < pathCount; i++)
            {
                var targetName = new DISPLAYCONFIG_TARGET_DEVICE_NAME
                {
                    header = new DISPLAYCONFIG_DEVICE_INFO_HEADER
                    {
                        type = DISPLAYCONFIG_DEVICE_INFO_GET_TARGET_NAME,
                        size = (uint)Marshal.SizeOf<DISPLAYCONFIG_TARGET_DEVICE_NAME>(),
                        adapterId = paths[i].targetInfo.adapterId,
                        id = paths[i].targetInfo.id
                    }
                };

                if (DisplayConfigGetDeviceInfo(ref targetName) == 0 &&
                    !string.IsNullOrWhiteSpace(targetName.monitorDevicePath) &&
                    !string.IsNullOrWhiteSpace(targetName.monitorFriendlyDeviceName))
                {
                    map[targetName.monitorDevicePath] = targetName.monitorFriendlyDeviceName;
                }
            }
        }
        catch
        {
            // Fall back to DISPLAY_DEVICE.DeviceString
        }

        return map;
    }

    private static (double ScaleX, double ScaleY) GetMonitorDpiScale(IntPtr hMonitor)
    {
        try
        {
            if (hMonitor != IntPtr.Zero && GetDpiForMonitor(hMonitor, MDT_EFFECTIVE_DPI, out uint dpiX, out uint dpiY) == 0)
            {
                double sx = dpiX > 0 ? dpiX / 96.0 : 1.0;
                double sy = dpiY > 0 ? dpiY / 96.0 : 1.0;
                return (sx, sy);
            }
        }
        catch
        {
            // shcore.dll fallback
        }

        return (1.0, 1.0);
    }

    public static bool TryGetTaskbarRightReservedLeft(
        IntPtr taskbarHwnd,
        bool isPrimaryTaskbar,
        RECT taskbarRect,
        double dpiScaleX,
        out int rightReservedLeftPx)
    {
        if (taskbarHwnd != IntPtr.Zero)
        {
            if (isPrimaryTaskbar)
            {
                IntPtr notifyHwnd = FindWindowEx(taskbarHwnd, IntPtr.Zero, "TrayNotifyWnd", null);
                if (notifyHwnd != IntPtr.Zero && GetWindowRect(notifyHwnd, out var notifyRect) && notifyRect.Width > 0)
                {
                    rightReservedLeftPx = notifyRect.Left;
                    return true;
                }
            }
            else
            {
                IntPtr clockHwnd = FindWindowEx(taskbarHwnd, IntPtr.Zero, "ClockWClass", null);
                if (clockHwnd != IntPtr.Zero && GetWindowRect(clockHwnd, out var clockRect) && clockRect.Width > 0)
                {
                    rightReservedLeftPx = clockRect.Left;
                    return true;
                }
            }
        }

        rightReservedLeftPx = taskbarRect.Right - (int)Math.Round(120.0 * dpiScaleX);
        return false;
    }

    public static bool TryGetVisibleWindowRectByTitle(
        string windowTitle,
        IntPtr excludeHwnd,
        out IntPtr foundHwnd,
        out RECT rect)
    {
        foundHwnd = FindWindow(null, windowTitle);
        if (foundHwnd != IntPtr.Zero && foundHwnd != excludeHwnd && IsWindowVisible(foundHwnd) && GetWindowRect(foundHwnd, out rect))
        {
            return true;
        }

        rect = default;
        return false;
    }

    public static bool IsWindows11CenteredTaskbar()
    {
        if (Environment.OSVersion.Version.Build < 22000)
            return false;

        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced",
                writable: false);
            if (key?.GetValue("TaskbarAl") is int alignment)
            {
                return alignment != 0;
            }
        }
        catch
        {
            // Default to centered on Windows 11
        }

        return true;
    }

    public static bool IsSystemTaskbarLightTheme()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
                writable: false);
            if (key?.GetValue("SystemUsesLightTheme") is int sysLight)
                return sysLight != 0;
            if (key?.GetValue("AppsUseLightTheme") is int appsLight)
                return appsLight != 0;
        }
        catch
        {
            // Default to dark taskbar theme
        }

        return false;
    }

    public static string GetWindowClassName(IntPtr hWnd)
    {
        if (hWnd == IntPtr.Zero)
            return string.Empty;

        var sb = new StringBuilder(256);
        int len = GetClassName(hWnd, sb, sb.Capacity);
        return len > 0 ? sb.ToString() : string.Empty;
    }

    public static bool IsFullscreenWindowActive(IntPtr targetMonitor, params IntPtr[] ownWindowHandles)
    {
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

        // Only suppress widget if the fullscreen foreground app is on the SAME monitor as this widget
        if (targetMonitor != IntPtr.Zero && fgMonitor != targetMonitor)
            return false;

        if (SHQueryUserNotificationState(out var state) == 0 &&
            state == QUERY_USER_NOTIFICATION_STATE.QUNS_RUNNING_D3D_FULL_SCREEN)
        {
            return true;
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
