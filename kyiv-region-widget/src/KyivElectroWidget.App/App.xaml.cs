using System.Threading;
using System.Windows;
using System.Windows.Threading;
using KyivElectroWidget.App.Interop;
using KyivElectroWidget.App.Services;
using KyivElectroWidget.App.ViewModels;
using KyivElectroWidget.App.Views;
using KyivElectroWidget.Core.Services;

namespace KyivElectroWidget.App;

public partial class App : System.Windows.Application
{
    private static readonly TimeSpan HoverOpenDelay = TimeSpan.FromMilliseconds(200);
    private static readonly TimeSpan HoverCloseGrace = TimeSpan.FromMilliseconds(240);

    private Mutex? _singleInstanceMutex;
    private SettingsService? _settingsService;
    private AutoStartService? _autoStartService;
    private ToastNotificationService? _toastService;
    private ScheduleCoordinator? _coordinator;
    private WidgetViewModel? _viewModel;
    private TaskbarWidgetWindow? _widgetWindow;
    private HoverPopupWindow? _popupWindow;
    private AddressSelectionWindow? _addressSelectionWindow;
    private TrayIconService? _trayIconService;

    private DispatcherTimer? _hoverOpenTimer;
    private DispatcherTimer? _hoverCloseTimer;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var profile = ProfileConfiguration.ParseFromArgs(e.Args);

        _singleInstanceMutex = new Mutex(true, profile.MutexName, out bool createdNew);
        if (!createdNew)
        {
            Shutdown();
            return;
        }

        var initialDefaultProvider = profile.CreateProvider();
        _settingsService = new SettingsService(profile.SettingsFilePath, initialDefaultProvider.DefaultSubQueue);
        _settingsService.Load(allowLegacyV1Migration: string.Equals(profile.ProfileName, "default", StringComparison.OrdinalIgnoreCase));

        // Restore persisted provider mode from active saved location, cherkasy, or legacy city address
        var activeSavedLocation = _settingsService.GetActiveLocation();
        string effectiveProviderId = activeSavedLocation is not null
            ? activeSavedLocation.ProviderId
            : string.Equals(_settingsService.Current.ProviderMode, "cherkasy", StringComparison.OrdinalIgnoreCase)
                ? "cherkasy"
                : (_settingsService.Current.ProviderMode == "kyiv-city" &&
                   _settingsService.GetSavedCityAddress() is not null
                    ? "kyiv-city"
                    : profile.ProviderId);

        var provider = string.Equals(effectiveProviderId, initialDefaultProvider.ProviderId, StringComparison.OrdinalIgnoreCase)
            ? initialDefaultProvider
            : profile.CreateProvider(effectiveProviderId);

        if (!ReferenceEquals(provider, initialDefaultProvider))
        {
            initialDefaultProvider.Dispose();
        }

        _autoStartService = new AutoStartService(profile);
        if (_autoStartService.IsEnabled())
        {
            // Keep registry path in sync if user moved the portable single-file .exe
            _autoStartService.SetEnabled(true);
        }

        _toastService = new ToastNotificationService(profile.AppUserModelId, provider.DisplayName);

        var todayCacheStore = new TodayScheduleCacheStore(profile.TodayCacheFilePath);
        _coordinator = new ScheduleCoordinator(
            provider,
            id => profile.CreateProvider(id),
            _settingsService,
            todayCacheStore);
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
        _popupWindow.RequestManageLocations = OpenCityAddressPicker;

        _trayIconService = new TrayIconService(
            _coordinator,
            _settingsService,
            _autoStartService,
            _viewModel,
            TogglePopupImmediately,
            OpenCityAddressPicker,
            () => _widgetWindow.SyncWithTaskbar(),
            () => _widgetWindow.ResetPositionToAutomatic(),
            ExitApplication,
            () => _widgetWindow.Hwnd,
            () => _widgetWindow.PrepareForContextMenu(),
            () => _widgetWindow.RestoreNoActivateStyle());

        _coordinator.ScheduleDiffDetected += (_, diff) =>
        {
            _toastService?.ShowScheduleChangeToast(diff, _trayIconService?.NotifyIcon);
        };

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

    private void OpenCityAddressPicker()
    {
        if (_settingsService is null || _coordinator is null)
            return;

        _hoverOpenTimer?.Stop();
        _hoverCloseTimer?.Stop();
        _popupWindow?.HidePopup();
        _trayIconService?.CloseContextMenu();

        if (_addressSelectionWindow is { IsVisible: true })
        {
            _addressSelectionWindow.Activate();
            return;
        }

        var dialog = new AddressSelectionWindow(
            _settingsService,
            () => _coordinator.ReloadAfterLocationsModifiedAsync());
        _addressSelectionWindow = dialog;
        try
        {
            dialog.ShowDialog();
        }
        finally
        {
            _addressSelectionWindow = null;
        }
    }

    private void ExitApplication()
    {
        _hoverOpenTimer?.Stop();
        _hoverCloseTimer?.Stop();

        _addressSelectionWindow?.Close();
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
