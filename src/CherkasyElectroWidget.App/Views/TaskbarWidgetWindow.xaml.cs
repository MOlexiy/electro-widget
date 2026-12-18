using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using CherkasyElectroWidget.App.Interop;
using CherkasyElectroWidget.App.Services;
using CherkasyElectroWidget.App.ViewModels;

namespace CherkasyElectroWidget.App.Views;

public partial class TaskbarWidgetWindow : Window
{
    private const double DefaultLeftMarginDip = 12.0;

    private readonly WidgetViewModel _viewModel;
    private readonly SettingsService _settingsService;
    private readonly DispatcherTimer _taskbarSyncTimer;

    private bool _isDragging;
    private double _dragStartScreenDipX;
    private double _dragStartWindowLeft;
    private bool _hiddenByFullscreen;

    public IntPtr Hwnd => new WindowInteropHelper(this).Handle;

    public Func<IntPtr>? GetPopupHwnd { get; set; }
    public Action? RequestHoverEnter { get; set; }
    public Action? RequestHoverLeave { get; set; }
    public Action? RequestImmediatePopupToggle { get; set; }
    public Action? RequestContextMenu { get; set; }

    public TaskbarWidgetWindow(WidgetViewModel viewModel, SettingsService settingsService)
    {
        InitializeComponent();
        _viewModel = viewModel;
        _settingsService = settingsService;
        DataContext = _viewModel;

        Loaded += OnLoaded;
        SizeChanged += (_, _) => SyncWithTaskbar();

        _taskbarSyncTimer = new DispatcherTimer(DispatcherPriority.Normal)
        {
            Interval = TimeSpan.FromMilliseconds(350)
        };
        _taskbarSyncTimer.Tick += (_, _) => SyncWithTaskbar();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        Win32Interop.ApplyToolWindowStyle(this, noActivate: true);
        SyncWithTaskbar();
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        SyncWithTaskbar();
        _taskbarSyncTimer.Start();
    }

    public void StopTracking()
    {
        _taskbarSyncTimer.Stop();
    }

    public Rect GetCurrentTaskbarDipRect()
    {
        if (Win32Interop.TryGetPrimaryTaskbarRect(out _, out var physicalTray))
        {
            return Win32Interop.ConvertPhysicalToDip(this, physicalTray);
        }

        var workArea = SystemParameters.WorkArea;
        return new Rect(workArea.Left, workArea.Bottom, workArea.Width, 48.0);
    }

    public void SyncWithTaskbar()
    {
        if (!IsLoaded && Hwnd == IntPtr.Zero)
            return;

        bool hasTaskbar = Win32Interop.TryGetPrimaryTaskbarRect(out IntPtr taskbarHwnd, out var physicalTray);
        IntPtr popupHwnd = GetPopupHwnd?.Invoke() ?? IntPtr.Zero;

        if (Win32Interop.IsFullscreenWindowActive(taskbarHwnd, Hwnd, popupHwnd))
        {
            if (!_hiddenByFullscreen)
            {
                _hiddenByFullscreen = true;
                RequestHoverLeave?.Invoke();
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

        double actualW = ActualWidth > 0 ? ActualWidth : MinWidth;
        double actualH = ActualHeight > 0 ? ActualHeight : Height;

        if (hasTaskbar)
        {
            Rect trayDip = Win32Interop.ConvertPhysicalToDip(this, physicalTray);
            bool isVerticalTaskbar = trayDip.Height > trayDip.Width;

            if (!isVerticalTaskbar)
            {
                double desiredHeight = trayDip.Height >= 46.0
                    ? 40.0
                    : Math.Clamp(trayDip.Height - 4.0, 28.0, 38.0);

                if (Math.Abs(Height - desiredHeight) > 0.5)
                {
                    Height = desiredHeight;
                    RootCard.Padding = desiredHeight < 34.0 ? new Thickness(8, 1, 10, 1) : new Thickness(10, 3, 12, 3);
                }

                actualW = ActualWidth > 0 ? ActualWidth : MinWidth;
                actualH = ActualHeight > 0 ? ActualHeight : Height;

                double minX = trayDip.Left + 4.0;
                double maxX = Math.Max(minX, trayDip.Right - actualW - 4.0);
                double targetLeft;

                if (_settingsService.Current.TaskbarOffsetX.HasValue)
                {
                    targetLeft = Math.Clamp(trayDip.Left + _settingsService.Current.TaskbarOffsetX.Value, minX, maxX);
                }
                else if (Win32Interop.IsWindows11CenteredTaskbar())
                {
                    targetLeft = Math.Clamp(trayDip.Left + DefaultLeftMarginDip, minX, maxX);
                }
                else
                {
                    double rightAnchor = trayDip.Right - 140.0;
                    if (Win32Interop.TryGetTrayNotifyRect(taskbarHwnd, out var notifyPhys))
                    {
                        Rect notifyDip = Win32Interop.ConvertPhysicalToDip(this, notifyPhys);
                        rightAnchor = notifyDip.Left;
                    }
                    targetLeft = Math.Clamp(rightAnchor - actualW - 8.0, minX, maxX);
                }

                double targetTop = trayDip.Top + (trayDip.Height - actualH) / 2.0;

                if (Math.Abs(Left - targetLeft) > 0.5)
                    Left = targetLeft;
                if (Math.Abs(Top - targetTop) > 0.5)
                    Top = targetTop;
            }
            else
            {
                if (Math.Abs(Height - 38.0) > 0.5) Height = 38.0;
                actualW = ActualWidth > 0 ? ActualWidth : MinWidth;
                actualH = ActualHeight > 0 ? ActualHeight : Height;

                double minY = trayDip.Top + 8.0;
                double maxY = Math.Max(minY, trayDip.Bottom - actualH - 8.0);
                double defaultY = maxY;
                if (Win32Interop.TryGetTrayNotifyRect(taskbarHwnd, out var notifyPhys))
                {
                    Rect notifyDip = Win32Interop.ConvertPhysicalToDip(this, notifyPhys);
                    defaultY = Math.Clamp(notifyDip.Top - actualH - 8.0, minY, maxY);
                }

                double targetTop = _settingsService.Current.TaskbarOffsetY.HasValue
                    ? Math.Clamp(trayDip.Top + _settingsService.Current.TaskbarOffsetY.Value, minY, maxY)
                    : defaultY;
                double targetLeft = trayDip.Width >= actualW
                    ? trayDip.Left + (trayDip.Width - actualW) / 2.0
                    : trayDip.Left <= 4 ? trayDip.Left + 2.0 : trayDip.Right - actualW - 2.0;

                if (Math.Abs(Left - targetLeft) > 0.5) Left = targetLeft;
                if (Math.Abs(Top - targetTop) > 0.5) Top = targetTop;
            }
        }
        else
        {
            var workArea = SystemParameters.WorkArea;
            Left = workArea.Left + DefaultLeftMarginDip;
            Top = workArea.Bottom - actualH - 4.0;
        }

        Win32Interop.EnsureTopmostAboveTaskbar(this);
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
        if (_viewModel.IsDragMode)
        {
            if (e.ClickCount >= 2)
            {
                // Double-click locks position immediately for convenience
                _viewModel.IsDragMode = false;
                e.Handled = true;
                return;
            }

            _isDragging = true;
            _dragStartScreenDipX = GetCursorDipX();
            _dragStartWindowLeft = Left;
            RootCard.CaptureMouse();
            e.Handled = true;
            return;
        }

        RequestImmediatePopupToggle?.Invoke();
        e.Handled = true;
    }

    private void RootCard_OnMouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (!_isDragging)
            return;

        Rect trayDip = GetCurrentTaskbarDipRect();
        double actualW = ActualWidth > 0 ? ActualWidth : MinWidth;
        double actualH = ActualHeight > 0 ? ActualHeight : Height;

        double deltaX = GetCursorDipX() - _dragStartScreenDipX;
        double minX = trayDip.Left + 4.0;
        double maxX = Math.Max(minX, trayDip.Right - actualW - 4.0);

        Left = Math.Clamp(_dragStartWindowLeft + deltaX, minX, maxX);
        Top = trayDip.Top + (trayDip.Height - actualH) / 2.0;
    }

    private void RootCard_OnMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_isDragging)
            return;

        _isDragging = false;
        RootCard.ReleaseMouseCapture();

        Rect trayDip = GetCurrentTaskbarDipRect();
        _settingsService.Current.TaskbarOffsetX = Math.Max(0, Left - trayDip.Left);
        _settingsService.Save();
        Win32Interop.EnsureTopmostAboveTaskbar(this);
        e.Handled = true;
    }

    private void RootCard_OnMouseRightButtonUp(object sender, MouseButtonEventArgs e)
    {
        RequestContextMenu?.Invoke();
        e.Handled = true;
    }

    private double GetCursorDipX()
    {
        var screenPt = System.Windows.Forms.Control.MousePosition;
        var rect = Win32Interop.ConvertPhysicalToDip(
            this,
            new Win32Interop.RECT { Left = screenPt.X, Top = screenPt.Y, Right = screenPt.X + 1, Bottom = screenPt.Y + 1 });
        return rect.Left;
    }
}
