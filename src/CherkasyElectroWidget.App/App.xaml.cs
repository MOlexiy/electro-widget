using System.Threading;
using System.Windows;
using System.Windows.Threading;
using CherkasyElectroWidget.App.Interop;
using CherkasyElectroWidget.App.Services;
using CherkasyElectroWidget.App.ViewModels;
using CherkasyElectroWidget.App.Views;

namespace CherkasyElectroWidget.App;

public partial class App : System.Windows.Application
{
    private static readonly TimeSpan HoverOpenDelay = TimeSpan.FromMilliseconds(200);
    private static readonly TimeSpan HoverCloseGrace = TimeSpan.FromMilliseconds(240);

    private Mutex? _singleInstanceMutex;
    private SettingsService? _settingsService;
    private AutoStartService? _autoStartService;
    private ScheduleCoordinator? _coordinator;
    private WidgetViewModel? _viewModel;
    private TaskbarWidgetWindow? _widgetWindow;
    private HoverPopupWindow? _popupWindow;
    private TrayIconService? _trayIconService;

    private DispatcherTimer? _hoverOpenTimer;
    private DispatcherTimer? _hoverCloseTimer;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _singleInstanceMutex = new Mutex(true, @"Local\CherkasyElectroWidget_SingleInstance", out bool createdNew);
        if (!createdNew)
        {
            Shutdown();
            return;
        }

        _settingsService = new SettingsService();
        _settingsService.Load();

        _autoStartService = new AutoStartService();
        if (_autoStartService.IsEnabled())
        {
            _autoStartService.SetEnabled(true);
        }
        _coordinator = new ScheduleCoordinator(_settingsService);
        _viewModel = new WidgetViewModel(_coordinator, _settingsService);

        _widgetWindow = new TaskbarWidgetWindow(_viewModel, _settingsService);
        _popupWindow = new HoverPopupWindow(_viewModel);

        _hoverOpenTimer = new DispatcherTimer { Interval = HoverOpenDelay };
        _hoverOpenTimer.Tick += (_, _) =>
        {
            _hoverOpenTimer.Stop();
            if (_widgetWindow is not null &&
                _viewModel is { IsDragMode: false } &&
                IsCursorInsideWindow(_widgetWindow))
            {
                _popupWindow?.ShowAboveWidget(_widgetWindow);
            }
        };

        _hoverCloseTimer = new DispatcherTimer { Interval = HoverCloseGrace };
        _hoverCloseTimer.Tick += (_, _) =>
        {
            _hoverCloseTimer.Stop();
            if (!IsCursorOverWidgetOrPopup())
            {
                _popupWindow?.HidePopup();
            }
        };

        _widgetWindow.GetPopupHwnd = () => _popupWindow?.Hwnd ?? IntPtr.Zero;
        _widgetWindow.RequestHoverEnter = OnHoverZoneEntered;
        _widgetWindow.RequestHoverLeave = OnHoverZoneLeft;
        _widgetWindow.RequestImmediatePopupToggle = TogglePopupImmediately;
        _widgetWindow.RequestContextMenu = () =>
        {
            _hoverOpenTimer.Stop();
            _hoverCloseTimer.Stop();
            _popupWindow?.HidePopup();
            _trayIconService?.ShowContextMenuAtCursor();
        };
        _widgetWindow.RequestCloseContextMenu = () => _trayIconService?.CloseContextMenu();

        _popupWindow.RequestHoverEnter = OnHoverZoneEntered;
        _popupWindow.RequestHoverLeave = OnHoverZoneLeft;

        _trayIconService = new TrayIconService(
            _coordinator,
            _settingsService,
            _autoStartService,
            _viewModel,
            TogglePopupImmediately,
            () => _widgetWindow.SyncWithTaskbar(),
            () => _widgetWindow.ResetPositionToAutomatic(),
            ExitApplication,
            () => _widgetWindow.Hwnd,
            () => _widgetWindow.PrepareForContextMenu(),
            () => _widgetWindow.RestoreNoActivateStyle());

        _widgetWindow.Show();
        _coordinator.Start();
    }

    private void OnHoverZoneEntered()
    {
        _hoverCloseTimer?.Stop();

        if (_popupWindow is { IsVisible: false })
        {
            _hoverOpenTimer?.Stop();
            _hoverOpenTimer?.Start();
        }
    }

    private void OnHoverZoneLeft()
    {
        _hoverOpenTimer?.Stop();
        _hoverCloseTimer?.Stop();
        _hoverCloseTimer?.Start();
    }

    private bool IsCursorOverWidgetOrPopup() =>
        (_widgetWindow is { IsVisible: true } && IsCursorInsideWindow(_widgetWindow)) ||
        (_popupWindow is { IsVisible: true } && IsCursorInsideWindow(_popupWindow));

    private static bool IsCursorInsideWindow(Window window)
    {
        if (!window.IsVisible)
            return false;

        if (window.IsMouseOver)
            return true;

        IntPtr hwnd = new System.Windows.Interop.WindowInteropHelper(window).Handle;
        if (hwnd == IntPtr.Zero || !Win32Interop.GetWindowRect(hwnd, out var rect))
            return false;

        var pt = System.Windows.Forms.Control.MousePosition;
        return pt.X >= rect.Left && pt.X <= rect.Right && pt.Y >= rect.Top && pt.Y <= rect.Bottom;
    }

    private void TogglePopupImmediately()
    {
        _hoverOpenTimer?.Stop();
        _hoverCloseTimer?.Stop();

        if (_popupWindow is null || _widgetWindow is null)
            return;

        if (_popupWindow.IsVisible)
        {
            _popupWindow.HidePopup();
        }
        else if (_viewModel is { IsDragMode: false })
        {
            _popupWindow.ShowAboveWidget(_widgetWindow);
        }
    }

    private void ExitApplication()
    {
        _hoverOpenTimer?.Stop();
        _hoverCloseTimer?.Stop();

        _widgetWindow?.StopTracking();
        _popupWindow?.Close();
        _widgetWindow?.Close();

        _trayIconService?.Dispose();
        _coordinator?.Dispose();

        if (_singleInstanceMutex is not null)
        {
            try
            {
                _singleInstanceMutex.ReleaseMutex();
            }
            catch
            {
                // Ignore if already released
            }
            _singleInstanceMutex.Dispose();
        }

        Shutdown();
    }
}
