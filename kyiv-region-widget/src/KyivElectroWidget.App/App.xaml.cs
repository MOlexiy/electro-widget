using System.IO;
using System.Runtime;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using KyivElectroWidget.App.Interop;
using KyivElectroWidget.App.Services;
using KyivElectroWidget.App.ViewModels;
using KyivElectroWidget.App.Views;
using KyivElectroWidget.Core.Regions;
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
    private string? _errorLogPath;

    private const int MaxErrorLogBytes = 128 * 1024;

    protected override void OnStartup(StartupEventArgs e)
    {
        // Avoid allocating ~75 MB of DirectX/GPU swapchains & shader caches for a tiny 40px taskbar text widget
        RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;

        base.OnStartup(e);

        var profile = ProfileConfiguration.ParseFromArgs(e.Args);
        _errorLogPath = Path.Combine(profile.DataDirectory, "error.log");
        RegisterGlobalExceptionHandlers();

        _singleInstanceMutex = new Mutex(true, profile.MutexName, out bool createdNew);
        if (!createdNew)
        {
            Shutdown();
            return;
        }

        var initialDefaultProvider = profile.CreateProvider();
        _settingsService = new SettingsService(profile.SettingsFilePath, initialDefaultProvider.DefaultSubQueue);
        _settingsService.Load(allowLegacyV1Migration: string.Equals(profile.ProfileName, "default", StringComparison.OrdinalIgnoreCase));

        // Restore persisted provider mode from active saved location or settings across all 23 regions
        var activeSavedLocation = _settingsService.GetActiveLocation();
        string effectiveProviderId = RegionCatalog.NormalizeProviderId(
            activeSavedLocation?.ProviderId ?? _settingsService.Current.ProviderMode);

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

        _hoverOpenTimer = new DispatcherTimer { Interval = HoverOpenDelay };
        _hoverOpenTimer.Tick += (_, _) =>
        {
            _hoverOpenTimer.Stop();
            if (_widgetWindow is not null &&
                _viewModel is { IsDragMode: false } &&
                IsCursorInsideWindow(_widgetWindow))
            {
                EnsurePopupWindow().ShowAboveWidget(_widgetWindow);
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

        _widgetWindow.GetPopupHwnd = () => _popupWindow is { IsVisible: true } ? _popupWindow.Hwnd : IntPtr.Zero;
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

        _trayIconService = new TrayIconService(
            _coordinator,
            _settingsService,
            _autoStartService,
            _viewModel,
            TogglePopupImmediately,
            OpenCityAddressPicker,
            () =>
            {
                _widgetWindow.InvalidateMonitorCache();
                _widgetWindow.SyncWithTaskbar();
            },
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

        // Reclaim one-time JIT & single-file decompression pages after initial schedule fetch settles
        _ = Task.Run(async () =>
        {
            await Task.Delay(TimeSpan.FromSeconds(10)).ConfigureAwait(false);
            GCSettings.LargeObjectHeapCompactionMode = GCLargeObjectHeapCompactionMode.CompactOnce;
            GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, blocking: true, compacting: true);
            GC.WaitForPendingFinalizers();
            try
            {
                using var proc = System.Diagnostics.Process.GetCurrentProcess();
                Win32Interop.EmptyWorkingSet(proc.Handle);
            }
            catch
            {
                // Non-critical optimization
            }
        });
    }

    private HoverPopupWindow EnsurePopupWindow()
    {
        if (_popupWindow is null)
        {
            _popupWindow = new HoverPopupWindow(_viewModel!)
            {
                RequestHoverEnter = OnHoverZoneEntered,
                RequestHoverLeave = OnHoverZoneLeft,
                RequestManageLocations = OpenCityAddressPicker
            };
        }
        return _popupWindow;
    }

    private void RegisterGlobalExceptionHandlers()
    {
        DispatcherUnhandledException += (_, args) =>
        {
            LogException("DispatcherUnhandledException", args.Exception);
            // Recover from non-fatal UI/interop exceptions instead of terminating the tray widget
            if (args.Exception is not OutOfMemoryException and not StackOverflowException)
            {
                args.Handled = true;
            }
        };

        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            LogException("UnobservedTaskException", args.Exception);
            args.SetObserved();
        };

        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            if (args.ExceptionObject is Exception ex)
            {
                LogException("AppDomainUnhandledException", ex);
            }
        };
    }

    private void LogException(string source, Exception ex)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(_errorLogPath))
                return;

            string? dir = Path.GetDirectoryName(_errorLogPath);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            if (File.Exists(_errorLogPath) && new FileInfo(_errorLogPath).Length > MaxErrorLogBytes)
            {
                string oldPath = $"{_errorLogPath}.old";
                File.Move(_errorLogPath, oldPath, overwrite: true);
            }

            string entry = $"[{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss zzz}] [{source}] {ex}{Environment.NewLine}{Environment.NewLine}";
            File.AppendAllText(_errorLogPath, entry, Encoding.UTF8);
        }
        catch
        {
            // Never throw from crash logger
        }
    }

    private void OnHoverZoneEntered()
    {
        _hoverCloseTimer?.Stop();

        if (_popupWindow is null or { IsVisible: false })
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

        if (_widgetWindow is null)
            return;

        if (_popupWindow is { IsVisible: true })
        {
            _popupWindow.HidePopup();
        }
        else if (_viewModel is { IsDragMode: false })
        {
            EnsurePopupWindow().ShowAboveWidget(_widgetWindow);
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
