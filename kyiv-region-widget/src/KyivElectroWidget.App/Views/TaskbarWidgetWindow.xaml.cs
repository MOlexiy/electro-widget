using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using KyivElectroWidget.App.Interop;
using KyivElectroWidget.App.Services;
using KyivElectroWidget.App.ViewModels;
using KyivElectroWidget.Core.Models;
using KyivElectroWidget.Core.Services;
using Microsoft.Win32;

namespace KyivElectroWidget.App.Views;

public partial class TaskbarWidgetWindow : Window
{
    private const string SiblingCherkasyWindowTitle = "Cherkasy Electro Taskbar Widget";

    private readonly WidgetViewModel _viewModel;
    private readonly SettingsService _settingsService;
    private readonly DispatcherTimer _taskbarSyncTimer;

    private Win32Interop.ResolvedMonitorInfo? _currentMonitor;
    private IReadOnlyList<Win32Interop.ResolvedMonitorInfo>? _cachedMonitors;
    private List<DisplayMonitorDescriptor>? _cachedDescriptors;
    private bool? _cachedWin11CenteredTaskbar;
    private IntPtr _hwnd;
    private bool _isDragging;
    private System.Drawing.Point _dragStartCursorPhys;
    private int _dragStartWindowPhysLeft;
    private int _dragStartWindowPhysTop;
    private bool _hiddenByFullscreen;
    private bool _displayEventsSubscribed;

    public IntPtr Hwnd => _hwnd != IntPtr.Zero ? _hwnd : (_hwnd = new WindowInteropHelper(this).Handle);

    public Func<IntPtr>? GetPopupHwnd { get; set; }
    public Action? RequestHoverEnter { get; set; }
    public Action? RequestHoverLeave { get; set; }
    public Action? RequestImmediatePopupToggle { get; set; }
    public Action? RequestContextMenu { get; set; }
    public Action? RequestCloseContextMenu { get; set; }

    public TaskbarWidgetWindow(WidgetViewModel viewModel, SettingsService settingsService)
    {
        InitializeComponent();
        _viewModel = viewModel;
        _settingsService = settingsService;
        DataContext = _viewModel;

        Loaded += OnLoaded;
        Closed += (_, _) => StopTracking();
        Deactivated += (_, _) => RequestCloseContextMenu?.Invoke();
        SizeChanged += (_, _) => SyncWithTaskbar();

        _taskbarSyncTimer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromMilliseconds(1000)
        };
        _taskbarSyncTimer.Tick += (_, _) => SyncWithTaskbar();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        _hwnd = new WindowInteropHelper(this).Handle;
        Win32Interop.ApplyToolWindowStyle(this, noActivate: true);
        SyncWithTaskbar();
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (!_displayEventsSubscribed)
        {
            SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
            SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
            _displayEventsSubscribed = true;
        }

        _viewModel.RefreshAppearance();
        SyncWithTaskbar();
        _taskbarSyncTimer.Start();
    }

    private void OnDisplaySettingsChanged(object? sender, EventArgs e)
    {
        InvalidateMonitorCache();
        Dispatcher.BeginInvoke(SyncWithTaskbar);
    }

    private void OnUserPreferenceChanged(object? sender, UserPreferenceChangedEventArgs e)
    {
        _cachedWin11CenteredTaskbar = null;
        Dispatcher.BeginInvoke(() =>
        {
            _viewModel.RefreshAppearance();
            SyncWithTaskbar();
        });
    }

    public void InvalidateMonitorCache()
    {
        _cachedMonitors = null;
        _cachedDescriptors = null;
        _currentMonitor = null;
        _cachedWin11CenteredTaskbar = null;
    }

    private IReadOnlyList<Win32Interop.ResolvedMonitorInfo> GetCachedMonitors()
    {
        bool hasStaleTaskbar = false;
        if (_cachedMonitors is not null)
        {
            for (int i = 0; i < _cachedMonitors.Count; i++)
            {
                IntPtr tb = _cachedMonitors[i].TaskbarHwnd;
                if (tb != IntPtr.Zero && !Win32Interop.IsWindow(tb))
                {
                    hasStaleTaskbar = true;
                    break;
                }
            }
        }

        if (_cachedMonitors is null || _cachedMonitors.Count == 0 || hasStaleTaskbar)
        {
            _cachedMonitors = Win32Interop.GetActiveMonitors();
            var descriptors = new List<DisplayMonitorDescriptor>(_cachedMonitors.Count);
            for (int i = 0; i < _cachedMonitors.Count; i++)
            {
                descriptors.Add(_cachedMonitors[i].Descriptor);
            }
            _cachedDescriptors = descriptors;
        }
        return _cachedMonitors;
    }

    public void PrepareForContextMenu()
    {
        IntPtr hwnd = Hwnd;
        if (hwnd == IntPtr.Zero)
            return;

        long exStyle = Win32Interop.GetWindowLongPtr(hwnd, Win32Interop.GWL_EXSTYLE);
        exStyle &= ~Win32Interop.WS_EX_NOACTIVATE;
        Win32Interop.SetWindowLongPtr(hwnd, Win32Interop.GWL_EXSTYLE, exStyle);
        Win32Interop.SetForegroundWindow(hwnd);
    }

    public void RestoreNoActivateStyle()
    {
        Win32Interop.ApplyToolWindowStyle(this, noActivate: true);
    }

    public void StopTracking()
    {
        _taskbarSyncTimer.Stop();
        if (_displayEventsSubscribed)
        {
            SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
            SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
            _displayEventsSubscribed = false;
        }
    }

    internal bool TryGetCurrentResolvedMonitor(out Win32Interop.ResolvedMonitorInfo monitor)
    {
        if (_currentMonitor is not null)
        {
            monitor = _currentMonitor;
            return true;
        }

        var monitors = Win32Interop.GetActiveMonitors();
        var resolved = MonitorSelectionResolver.Resolve(
            monitors.Select(m => m.Descriptor).ToList(),
            _settingsService.Current.PreferredMonitorId);

        if (resolved is not null)
        {
            var found = monitors.FirstOrDefault(m => m.Descriptor.PersistentId == resolved.Monitor.PersistentId);
            if (found is not null)
            {
                _currentMonitor = found;
                monitor = found;
                return true;
            }
        }

        monitor = null!;
        return false;
    }

    public void ResetPositionToAutomatic()
    {
        if (TryGetCurrentResolvedMonitor(out var target))
        {
            _settingsService.ResetOffsetForMonitor(target.Descriptor.PersistentId, target.Descriptor.IsPrimary);
        }
        else
        {
            _settingsService.ResetOffsetForMonitor(string.Empty, isPrimary: true);
        }

        SyncWithTaskbar();
    }

    public void SyncWithTaskbar()
    {
        if (!IsLoaded && Hwnd == IntPtr.Zero)
            return;

        var monitors = GetCachedMonitors();
        if (monitors.Count == 0 || _cachedDescriptors is null)
            return;

        var resolved = MonitorSelectionResolver.Resolve(
            _cachedDescriptors,
            _settingsService.Current.PreferredMonitorId);

        if (resolved is null)
            return;

        Win32Interop.ResolvedMonitorInfo? target = null;
        for (int i = 0; i < monitors.Count; i++)
        {
            if (string.Equals(monitors[i].Descriptor.PersistentId, resolved.Monitor.PersistentId, StringComparison.Ordinal))
            {
                target = monitors[i];
                break;
            }
        }
        target ??= monitors[0];
        _currentMonitor = target;

        IntPtr popupHwnd = GetPopupHwnd?.Invoke() ?? IntPtr.Zero;

        if (Win32Interop.IsFullscreenWindowActive(target.HMonitor, Hwnd, popupHwnd))
        {
            if (!_hiddenByFullscreen)
            {
                _hiddenByFullscreen = true;
                RequestHoverLeave?.Invoke();
                RequestCloseContextMenu?.Invoke();
                Hide();
            }
            return;
        }

        if (_hiddenByFullscreen)
        {
            _hiddenByFullscreen = false;
            Show();
            Win32Interop.ApplyToolWindowStyle(this, noActivate: true);
        }

        if (_isDragging)
            return;

        var trayPhys = target.TaskbarHwnd != IntPtr.Zero &&
                       Win32Interop.GetWindowRect(target.TaskbarHwnd, out var liveTrayRect) &&
                       liveTrayRect.Width > 0 &&
                       liveTrayRect.Height > 0
            ? liveTrayRect
            : target.TaskbarRect;
        bool isVerticalTaskbar = trayPhys.Height > trayPhys.Width;
        double trayHeightDip = trayPhys.Height / target.DpiScaleY;

        if (!isVerticalTaskbar)
        {
            double desiredHeightDip = trayHeightDip >= 46.0
                ? 40.0
                : Math.Clamp(trayHeightDip - 4.0, 28.0, 38.0);

            if (Math.Abs(Height - desiredHeightDip) > 0.5)
            {
                Height = desiredHeightDip;
                RootCard.Padding = desiredHeightDip < 34.0 ? new Thickness(8, 1, 10, 1) : new Thickness(10, 3, 12, 3);
            }
        }
        else if (Math.Abs(Height - 38.0) > 0.5)
        {
            Height = 38.0;
        }

        double actualWdip = ActualWidth > 0 ? ActualWidth : MinWidth;
        double actualHdip = ActualHeight > 0 ? ActualHeight : Height;
        int physW = (int)Math.Round(actualWdip * target.DpiScaleX);
        int physH = (int)Math.Round(actualHdip * target.DpiScaleY);

        int targetPhysX;
        int targetPhysY;

        if (!isVerticalTaskbar)
        {
            targetPhysX = ComputeHorizontalTargetPhysX(target, physW);
            targetPhysY = trayPhys.Top + (trayPhys.Height - physH) / 2;
        }
        else
        {
            int padPx = (int)Math.Round(8.0 * target.DpiScaleY);
            int minY = trayPhys.Top + padPx;
            int maxY = Math.Max(minY, trayPhys.Bottom - physH - padPx);

            double? savedOffsetY = _settingsService.GetOffsetY(target.Descriptor.PersistentId, target.Descriptor.IsPrimary);
            if (savedOffsetY.HasValue)
            {
                targetPhysY = Math.Clamp(trayPhys.Top + (int)Math.Round(savedOffsetY.Value * target.DpiScaleY), minY, maxY);
            }
            else if (Win32Interop.TryGetTaskbarRightReservedLeft(target.TaskbarHwnd, target.IsPrimaryTaskbar, trayPhys, target.DpiScaleX, out int _))
            {
                targetPhysY = maxY;
            }
            else
            {
                targetPhysY = maxY;
            }

            targetPhysX = trayPhys.Width >= physW
                ? trayPhys.Left + (trayPhys.Width - physW) / 2
                : trayPhys.Left <= target.MonitorRect.Left + 4
                    ? trayPhys.Left + 2
                    : trayPhys.Right - physW - 2;
        }

        Win32Interop.MoveAndEnsureTopmost(Hwnd, targetPhysX, targetPhysY);
    }

    private int ComputeHorizontalTargetPhysX(Win32Interop.ResolvedMonitorInfo target, int physW)
    {
        var trayPhys = target.TaskbarRect;
        int edgePadPx = (int)Math.Round(4.0 * target.DpiScaleX);
        int minX = trayPhys.Left + edgePadPx;
        int maxX = Math.Max(minX, trayPhys.Right - physW - edgePadPx);

        double? savedOffsetX = _settingsService.GetOffsetX(target.Descriptor.PersistentId, target.Descriptor.IsPrimary);
        if (savedOffsetX.HasValue)
        {
            int savedPhysX = trayPhys.Left + (int)Math.Round(savedOffsetX.Value * target.DpiScaleX);
            return Math.Clamp(savedPhysX, minX, maxX);
        }

        bool hasSiblingOnSameMonitor =
            Win32Interop.TryGetVisibleWindowRectByTitle(SiblingCherkasyWindowTitle, Hwnd, out IntPtr cherkasyHwnd, out var cherkasyPhys) &&
            Win32Interop.MonitorFromWindow(cherkasyHwnd, Win32Interop.MONITOR_DEFAULTTONEAREST) == target.HMonitor;

        int gapPx = (int)Math.Round(8.0 * target.DpiScaleX);

        bool isCenteredTaskbar = _cachedWin11CenteredTaskbar ??= Win32Interop.IsWindows11CenteredTaskbar();
        if (isCenteredTaskbar)
        {
            if (hasSiblingOnSameMonitor && cherkasyPhys.Left < trayPhys.Left + (int)(trayPhys.Width * 0.45))
            {
                return Math.Clamp(cherkasyPhys.Right + gapPx, minX, maxX);
            }

            return Math.Clamp(trayPhys.Left + (int)Math.Round(12.0 * target.DpiScaleX), minX, maxX);
        }

        Win32Interop.TryGetTaskbarRightReservedLeft(
            target.TaskbarHwnd,
            target.IsPrimaryTaskbar,
            trayPhys,
            target.DpiScaleX,
            out int rightAnchorPx);

        int candidateLeft = rightAnchorPx - physW - gapPx;

        if (hasSiblingOnSameMonitor)
        {
            int overlapPad = (int)Math.Round(6.0 * target.DpiScaleX);
            bool overlaps = candidateLeft < cherkasyPhys.Right + overlapPad && candidateLeft + physW + overlapPad > cherkasyPhys.Left;
            if (overlaps)
            {
                candidateLeft = cherkasyPhys.Left - physW - gapPx;
            }
        }

        return Math.Clamp(candidateLeft, minX, maxX);
    }

    private void RootCard_OnMouseEnter(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (!_viewModel.IsDragMode && !_isDragging)
        {
            RequestHoverEnter?.Invoke();
        }
    }

    private void RootCard_OnMouseLeave(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (!_isDragging)
        {
            RequestHoverLeave?.Invoke();
        }
    }

    private void RootCard_OnMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        RequestCloseContextMenu?.Invoke();

        if (_viewModel.IsDragMode)
        {
            if (e.ClickCount >= 2)
            {
                _viewModel.IsDragMode = false;
                e.Handled = true;
                return;
            }

            _isDragging = true;
            _dragStartCursorPhys = System.Windows.Forms.Control.MousePosition;
            if (Win32Interop.GetWindowRect(Hwnd, out var rect))
            {
                _dragStartWindowPhysLeft = rect.Left;
                _dragStartWindowPhysTop = rect.Top;
            }
            RootCard.CaptureMouse();
            e.Handled = true;
            return;
        }

        RequestImmediatePopupToggle?.Invoke();
        e.Handled = true;
    }

    private void RootCard_OnMouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (!_isDragging || !TryGetCurrentResolvedMonitor(out var target))
            return;

        var trayPhys = target.TaskbarRect;
        double actualWdip = ActualWidth > 0 ? ActualWidth : MinWidth;
        double actualHdip = ActualHeight > 0 ? ActualHeight : Height;
        int physW = (int)Math.Round(actualWdip * target.DpiScaleX);
        int physH = (int)Math.Round(actualHdip * target.DpiScaleY);

        var cursor = System.Windows.Forms.Control.MousePosition;

        if (trayPhys.Height <= trayPhys.Width)
        {
            int deltaX = cursor.X - _dragStartCursorPhys.X;
            int padPx = (int)Math.Round(4.0 * target.DpiScaleX);
            int minX = trayPhys.Left + padPx;
            int maxX = Math.Max(minX, trayPhys.Right - physW - padPx);

            int newX = Math.Clamp(_dragStartWindowPhysLeft + deltaX, minX, maxX);
            int newY = trayPhys.Top + (trayPhys.Height - physH) / 2;
            Win32Interop.MoveAndEnsureTopmost(Hwnd, newX, newY);
        }
        else
        {
            int deltaY = cursor.Y - _dragStartCursorPhys.Y;
            int padPx = (int)Math.Round(8.0 * target.DpiScaleY);
            int minY = trayPhys.Top + padPx;
            int maxY = Math.Max(minY, trayPhys.Bottom - physH - padPx);

            int newY = Math.Clamp(_dragStartWindowPhysTop + deltaY, minY, maxY);
            Win32Interop.MoveAndEnsureTopmost(Hwnd, _dragStartWindowPhysLeft, newY);
        }
    }

    private void RootCard_OnMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_isDragging)
            return;

        _isDragging = false;
        RootCard.ReleaseMouseCapture();

        if (TryGetCurrentResolvedMonitor(out var target) && Win32Interop.GetWindowRect(Hwnd, out var rect))
        {
            var trayPhys = target.TaskbarRect;
            if (trayPhys.Height <= trayPhys.Width)
            {
                double offsetDip = Math.Max(0, (rect.Left - trayPhys.Left) / target.DpiScaleX);
                _settingsService.SetOffsetX(target.Descriptor.PersistentId, target.Descriptor.IsPrimary, offsetDip);
            }
            else
            {
                double offsetDip = Math.Max(0, (rect.Top - trayPhys.Top) / target.DpiScaleY);
                _settingsService.SetOffsetY(target.Descriptor.PersistentId, target.Descriptor.IsPrimary, offsetDip);
            }
        }

        Win32Interop.EnsureTopmostAboveTaskbar(this);
        e.Handled = true;
    }

    private void RootCard_OnMouseRightButtonUp(object sender, MouseButtonEventArgs e)
    {
        RequestContextMenu?.Invoke();
        e.Handled = true;
    }
}
