using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using KyivElectroWidget.App.Interop;
using KyivElectroWidget.App.ViewModels;
using KyivElectroWidget.Core.Models;

namespace KyivElectroWidget.App.Services;

public sealed class TrayIconService : IDisposable
{
    private readonly ScheduleCoordinator _coordinator;
    private readonly SettingsService _settingsService;
    private readonly AutoStartService _autoStartService;
    private readonly WidgetViewModel _viewModel;
    private readonly Action _onTogglePopupRequested;
    private readonly Action _onSelectCityAddressRequested;
    private readonly Action _onMonitorChanged;
    private readonly Action _onResetPositionRequested;
    private readonly Action _onExitRequested;

    private readonly NotifyIcon _notifyIcon;
    private readonly ContextMenuStrip _contextMenu;
    private readonly ToolStripMenuItem _headerItem;
    private readonly ToolStripMenuItem _subQueueRootItem;
    private readonly ToolStripMenuItem _cityAddressItem;
    private readonly ToolStripMenuItem _monitorRootItem;
    private readonly ToolStripMenuItem _iconVisibilityRootItem;
    private readonly ToolStripMenuItem _showGreenIconItem;
    private readonly ToolStripMenuItem _showYellowIconItem;
    private readonly ToolStripMenuItem _showRedIconItem;
    private readonly Dictionary<string, ToolStripMenuItem> _subQueueItems = new(StringComparer.Ordinal);
    private readonly ToolStripMenuItem _refreshNowItem;
    private readonly ToolStripMenuItem _toastToggleItem;
    private readonly ToolStripMenuItem _autoStartItem;
    private readonly ToolStripMenuItem _dragModeItem;

    private readonly MenuOwnerNativeWindow _menuOwnerWindow;
    private readonly System.Windows.Forms.Timer _menuWatchdogTimer;
    private readonly Win32Interop.LowLevelHookProc _mouseHookProc;
    private readonly Win32Interop.LowLevelHookProc _keyboardHookProc;

    private IntPtr _mouseHookHandle = IntPtr.Zero;
    private IntPtr _keyboardHookHandle = IntPtr.Zero;
    private IntPtr _currentIconHandle = IntPtr.Zero;
    private PowerIndicatorState? _renderedIconState;

    public NotifyIcon NotifyIcon => _notifyIcon;

    public TrayIconService(
        ScheduleCoordinator coordinator,
        SettingsService settingsService,
        AutoStartService autoStartService,
        WidgetViewModel viewModel,
        Action onTogglePopupRequested,
        Action onSelectCityAddressRequested,
        Action onMonitorChanged,
        Action onResetPositionRequested,
        Action onExitRequested)
    {
        _coordinator = coordinator;
        _settingsService = settingsService;
        _autoStartService = autoStartService;
        _viewModel = viewModel;
        _onTogglePopupRequested = onTogglePopupRequested;
        _onSelectCityAddressRequested = onSelectCityAddressRequested;
        _onMonitorChanged = onMonitorChanged;
        _onResetPositionRequested = onResetPositionRequested;
        _onExitRequested = onExitRequested;

        _mouseHookProc = MouseHookCallback;
        _keyboardHookProc = KeyboardHookCallback;
        _menuOwnerWindow = new MenuOwnerNativeWindow(() => RequestCloseContextMenuAsync());

        _menuWatchdogTimer = new System.Windows.Forms.Timer { Interval = 120 };
        _menuWatchdogTimer.Tick += (_, _) =>
        {
            if (_contextMenu is not { Visible: true })
            {
                _menuWatchdogTimer.Stop();
                return;
            }

            IntPtr fg = Win32Interop.GetForegroundWindow();
            if (fg != IntPtr.Zero &&
                fg != _menuOwnerWindow.Handle &&
                !IsHandlePartOfOpenMenus(fg))
            {
                CloseContextMenu();
            }
        };

        _contextMenu = new ContextMenuStrip
        {
            Renderer = new DarkWin11MenuRenderer(),
            BackColor = Color.FromArgb(30, 33, 40),
            ForeColor = Color.FromArgb(243, 244, 246),
            Font = new Font("Segoe UI", 9.5f, FontStyle.Regular),
            ShowImageMargin = true
        };

        _headerItem = new ToolStripMenuItem(_coordinator.Provider.DisplayName)
        {
            Enabled = false
        };

        _subQueueRootItem = new ToolStripMenuItem("Область: Група");
        foreach (string queue in SubQueueId.All)
        {
            var item = new ToolStripMenuItem($"Група {queue}")
            {
                ForeColor = Color.FromArgb(243, 244, 246),
                BackColor = Color.FromArgb(30, 33, 40)
            };
            string captured = queue;
            item.Click += (_, _) => _coordinator.SetSubQueue(captured);
            _subQueueItems[queue] = item;
            _subQueueRootItem.DropDownItems.Add(item);
        }
        StyleSubDropDown(_subQueueRootItem);

        _cityAddressItem = new ToolStripMenuItem("м. Київ: обрати за адресою...");
        _cityAddressItem.Click += (_, _) => _onSelectCityAddressRequested();

        _monitorRootItem = new ToolStripMenuItem("Монітор");
        StyleSubDropDown(_monitorRootItem);

        _iconVisibilityRootItem = new ToolStripMenuItem("Іконка на панелі");
        _showGreenIconItem = CreateStyledSubItem("Зелена (Світло є)");
        _showGreenIconItem.Click += (_, _) =>
        {
            var s = _settingsService.Current;
            _settingsService.SetIconVisibility(!s.ShowIconOnPowerOn, s.ShowIconOnOutageSoon, s.ShowIconOnPowerOff);
            _viewModel.RefreshAppearance();
            UpdateMenuChecks();
        };

        _showYellowIconItem = CreateStyledSubItem("Жовта (Скоро вимкнення)");
        _showYellowIconItem.Click += (_, _) =>
        {
            var s = _settingsService.Current;
            _settingsService.SetIconVisibility(s.ShowIconOnPowerOn, !s.ShowIconOnOutageSoon, s.ShowIconOnPowerOff);
            _viewModel.RefreshAppearance();
            UpdateMenuChecks();
        };

        _showRedIconItem = CreateStyledSubItem("Червона (Немає світла)");
        _showRedIconItem.Click += (_, _) =>
        {
            var s = _settingsService.Current;
            _settingsService.SetIconVisibility(s.ShowIconOnPowerOn, s.ShowIconOnOutageSoon, !s.ShowIconOnPowerOff);
            _viewModel.RefreshAppearance();
            UpdateMenuChecks();
        };

        var showAllIconsItem = CreateStyledSubItem("Показувати всі");
        showAllIconsItem.Click += (_, _) =>
        {
            _settingsService.SetIconVisibility(true, true, true);
            _viewModel.RefreshAppearance();
            UpdateMenuChecks();
        };

        var hideAllIconsItem = CreateStyledSubItem("Приховати всі (тільки текст)");
        hideAllIconsItem.Click += (_, _) =>
        {
            _settingsService.SetIconVisibility(false, false, false);
            _viewModel.RefreshAppearance();
            UpdateMenuChecks();
        };

        _iconVisibilityRootItem.DropDownItems.Add(_showGreenIconItem);
        _iconVisibilityRootItem.DropDownItems.Add(_showYellowIconItem);
        _iconVisibilityRootItem.DropDownItems.Add(_showRedIconItem);
        _iconVisibilityRootItem.DropDownItems.Add(new ToolStripSeparator());
        _iconVisibilityRootItem.DropDownItems.Add(showAllIconsItem);
        _iconVisibilityRootItem.DropDownItems.Add(hideAllIconsItem);
        StyleSubDropDown(_iconVisibilityRootItem);

        _refreshNowItem = new ToolStripMenuItem("Оновити зараз");
        _refreshNowItem.Click += async (_, _) => await _coordinator.RefreshAsync();

        _toastToggleItem = new ToolStripMenuItem("Toast-сповіщення про зміни");
        _toastToggleItem.Click += (_, _) =>
        {
            bool next = !_settingsService.Current.EnableToastNotifications;
            _coordinator.SetEnableToastNotifications(next);
            UpdateMenuChecks();
        };

        _autoStartItem = new ToolStripMenuItem("Автозапуск з Windows");
        _autoStartItem.Click += (_, _) =>
        {
            bool target = !_autoStartService.IsEnabled();
            _autoStartService.SetEnabled(target);
            UpdateMenuChecks();
        };

        _dragModeItem = new ToolStripMenuItem("Змінити позицію на панелі");
        _dragModeItem.Click += (_, _) =>
        {
            _viewModel.IsDragMode = !_viewModel.IsDragMode;
            UpdateMenuChecks();
        };

        var resetPositionItem = new ToolStripMenuItem("Скинути позицію (авто)");
        resetPositionItem.Click += (_, _) =>
        {
            _viewModel.IsDragMode = false;
            _onResetPositionRequested();
            UpdateMenuChecks();
        };

        var exitItem = new ToolStripMenuItem("Вихід");
        exitItem.Click += (_, _) => _onExitRequested();

        _contextMenu.Items.Add(_headerItem);
        _contextMenu.Items.Add(new ToolStripSeparator());
        _contextMenu.Items.Add(_subQueueRootItem);
        _contextMenu.Items.Add(_cityAddressItem);
        _contextMenu.Items.Add(_monitorRootItem);
        _contextMenu.Items.Add(_iconVisibilityRootItem);
        _contextMenu.Items.Add(_refreshNowItem);
        _contextMenu.Items.Add(new ToolStripSeparator());
        _contextMenu.Items.Add(_toastToggleItem);
        _contextMenu.Items.Add(_autoStartItem);
        _contextMenu.Items.Add(_dragModeItem);
        _contextMenu.Items.Add(resetPositionItem);
        _contextMenu.Items.Add(new ToolStripSeparator());
        _contextMenu.Items.Add(exitItem);

        _contextMenu.Opening += (_, _) => UpdateMenuChecks();
        _contextMenu.Opened += (_, _) => OnContextMenuOpened();
        _contextMenu.Closed += (_, _) => OnContextMenuClosed();

        _notifyIcon = new NotifyIcon
        {
            ContextMenuStrip = _contextMenu,
            Visible = true
        };

        _notifyIcon.MouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left)
            {
                _onTogglePopupRequested();
            }
        };

        _coordinator.StateChanged += (_, _) => SyncTrayState();
        _viewModel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(WidgetViewModel.IsDragMode))
            {
                UpdateMenuChecks();
            }
        };

        SyncTrayState();
    }

    public void ShowContextMenuAtCursor()
    {
        UpdateMenuChecks();
        Win32Interop.SetForegroundWindow(_menuOwnerWindow.Handle);
        _contextMenu.Show(Control.MousePosition);
        Win32Interop.PostMessage(_menuOwnerWindow.Handle, Win32Interop.WM_NULL, IntPtr.Zero, IntPtr.Zero);
    }

    public void CloseContextMenu()
    {
        if (_contextMenu.Visible)
        {
            _contextMenu.Close(ToolStripDropDownCloseReason.AppFocusChange);
        }
    }

    private void RequestCloseContextMenuAsync()
    {
        if (!_contextMenu.Visible || _contextMenu.IsDisposed)
            return;

        if (_contextMenu.InvokeRequired)
        {
            _contextMenu.BeginInvoke(CloseContextMenu);
        }
        else
        {
            _contextMenu.BeginInvoke(CloseContextMenu);
        }
    }

    private void OnContextMenuOpened()
    {
        InstallMenuHooks();
        _menuWatchdogTimer.Start();
    }

    private void OnContextMenuClosed()
    {
        _menuWatchdogTimer.Stop();
        UninstallMenuHooks();
    }

    private void InstallMenuHooks()
    {
        UninstallMenuHooks();

        IntPtr hMod = Win32Interop.GetModuleHandle(null);
        _mouseHookHandle = Win32Interop.SetWindowsHookEx(Win32Interop.WH_MOUSE_LL, _mouseHookProc, hMod, 0);
        _keyboardHookHandle = Win32Interop.SetWindowsHookEx(Win32Interop.WH_KEYBOARD_LL, _keyboardHookProc, hMod, 0);
    }

    private void UninstallMenuHooks()
    {
        if (_mouseHookHandle != IntPtr.Zero)
        {
            Win32Interop.UnhookWindowsHookEx(_mouseHookHandle);
            _mouseHookHandle = IntPtr.Zero;
        }

        if (_keyboardHookHandle != IntPtr.Zero)
        {
            Win32Interop.UnhookWindowsHookEx(_keyboardHookHandle);
            _keyboardHookHandle = IntPtr.Zero;
        }
    }

    private IntPtr MouseHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && _contextMenu.Visible)
        {
            int msg = wParam.ToInt32();
            if (msg is Win32Interop.WM_LBUTTONDOWN
                or Win32Interop.WM_RBUTTONDOWN
                or Win32Interop.WM_MBUTTONDOWN
                or Win32Interop.WM_NCLBUTTONDOWN
                or Win32Interop.WM_NCRBUTTONDOWN)
            {
                var hookStruct = Marshal.PtrToStructure<Win32Interop.MSLLHOOKSTRUCT>(lParam);
                if (!IsPhysicalPointInsideOpenMenus(hookStruct.pt.X, hookStruct.pt.Y))
                {
                    RequestCloseContextMenuAsync();
                }
            }
        }

        return Win32Interop.CallNextHookEx(_mouseHookHandle, nCode, wParam, lParam);
    }

    private IntPtr KeyboardHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && _contextMenu.Visible)
        {
            int msg = wParam.ToInt32();
            if (msg is Win32Interop.WM_KEYDOWN or Win32Interop.WM_SYSKEYDOWN)
            {
                var hookStruct = Marshal.PtrToStructure<Win32Interop.KBDLLHOOKSTRUCT>(lParam);
                int vk = (int)hookStruct.vkCode;
                if (vk is Win32Interop.VK_ESCAPE or Win32Interop.VK_LWIN or Win32Interop.VK_RWIN or Win32Interop.VK_TAB)
                {
                    RequestCloseContextMenuAsync();
                }
            }
        }

        return Win32Interop.CallNextHookEx(_keyboardHookHandle, nCode, wParam, lParam);
    }

    private bool IsPhysicalPointInsideOpenMenus(int physX, int physY)
    {
        if (_contextMenu.Visible && !_contextMenu.IsDisposed && ContainsPhysicalPoint(_contextMenu.Handle, physX, physY))
            return true;

        return AnyDropDownContainsPoint(_contextMenu.Items, physX, physY);
    }

    private static bool AnyDropDownContainsPoint(ToolStripItemCollection items, int physX, int physY)
    {
        foreach (ToolStripItem item in items)
        {
            if (item is ToolStripDropDownItem dropDownItem &&
                dropDownItem.HasDropDown &&
                dropDownItem.DropDown.Visible &&
                !dropDownItem.DropDown.IsDisposed)
            {
                if (ContainsPhysicalPoint(dropDownItem.DropDown.Handle, physX, physY))
                    return true;

                if (AnyDropDownContainsPoint(dropDownItem.DropDownItems, physX, physY))
                    return true;
            }
        }

        return false;
    }

    private bool IsHandlePartOfOpenMenus(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero)
            return false;

        if (_contextMenu.Visible && !_contextMenu.IsDisposed && _contextMenu.Handle == hwnd)
            return true;

        return AnyDropDownMatchesHandle(_contextMenu.Items, hwnd);
    }

    private static bool AnyDropDownMatchesHandle(ToolStripItemCollection items, IntPtr hwnd)
    {
        foreach (ToolStripItem item in items)
        {
            if (item is ToolStripDropDownItem dropDownItem &&
                dropDownItem.HasDropDown &&
                dropDownItem.DropDown.Visible &&
                !dropDownItem.DropDown.IsDisposed)
            {
                if (dropDownItem.DropDown.Handle == hwnd)
                    return true;

                if (AnyDropDownMatchesHandle(dropDownItem.DropDownItems, hwnd))
                    return true;
            }
        }

        return false;
    }

    private static bool ContainsPhysicalPoint(IntPtr hwnd, int physX, int physY)
    {
        if (hwnd == IntPtr.Zero || !Win32Interop.GetWindowRect(hwnd, out var rect))
            return false;

        return physX >= rect.Left && physX <= rect.Right && physY >= rect.Top && physY <= rect.Bottom;
    }

    private static ToolStripMenuItem CreateStyledSubItem(string text) => new(text)
    {
        ForeColor = Color.FromArgb(243, 244, 246),
        BackColor = Color.FromArgb(30, 33, 40)
    };

    private void StyleSubDropDown(ToolStripMenuItem rootItem)
    {
        if (rootItem.DropDown is ToolStripDropDownMenu subDropDown)
        {
            subDropDown.BackColor = Color.FromArgb(30, 33, 40);
            subDropDown.ForeColor = Color.FromArgb(243, 244, 246);
            subDropDown.Renderer = _contextMenu.Renderer;
        }
    }

    private void RebuildMonitorSubmenu()
    {
        _monitorRootItem.DropDownItems.Clear();

        string? preferredId = _settingsService.Current.PreferredMonitorId;
        bool isAuto = string.IsNullOrWhiteSpace(preferredId);

        var autoItem = new ToolStripMenuItem("Авто (Основний монітор)")
        {
            Checked = isAuto,
            ForeColor = Color.FromArgb(243, 244, 246),
            BackColor = Color.FromArgb(30, 33, 40)
        };
        autoItem.Click += (_, _) =>
        {
            _settingsService.SetPreferredMonitor(null, null);
            _onMonitorChanged();
            UpdateMenuChecks();
        };
        _monitorRootItem.DropDownItems.Add(autoItem);
        _monitorRootItem.DropDownItems.Add(new ToolStripSeparator());

        var activeMonitors = Win32Interop.GetActiveMonitors();
        bool matchedPreferred = false;

        for (int i = 0; i < activeMonitors.Count; i++)
        {
            var m = activeMonitors[i];
            bool isSelected = !isAuto &&
                              (string.Equals(m.Descriptor.PersistentId, preferredId, StringComparison.OrdinalIgnoreCase) ||
                               string.Equals(m.Descriptor.DeviceName, preferredId, StringComparison.OrdinalIgnoreCase));

            if (isSelected)
            {
                matchedPreferred = true;
            }

            string primaryTag = m.Descriptor.IsPrimary ? ", Основний" : string.Empty;
            string label = $"{i + 1}: {m.Descriptor.FriendlyName} ({m.Descriptor.WidthPx}×{m.Descriptor.HeightPx}{primaryTag})";

            var monItem = new ToolStripMenuItem(label)
            {
                Checked = isSelected,
                ForeColor = Color.FromArgb(243, 244, 246),
                BackColor = Color.FromArgb(30, 33, 40)
            };

            string capturedId = m.Descriptor.PersistentId;
            string capturedName = m.Descriptor.FriendlyName;
            monItem.Click += (_, _) =>
            {
                _settingsService.SetPreferredMonitor(capturedId, capturedName);
                _onMonitorChanged();
                UpdateMenuChecks();
            };

            _monitorRootItem.DropDownItems.Add(monItem);
        }

        if (!isAuto && !matchedPreferred)
        {
            string savedName = _settingsService.Current.PreferredMonitorName ?? "Обраний монітор";
            var offlineItem = new ToolStripMenuItem($"Обраний: {savedName} (вимкнений — автоповернення)")
            {
                Checked = true,
                Enabled = false,
                BackColor = Color.FromArgb(30, 33, 40)
            };
            _monitorRootItem.DropDownItems.Add(new ToolStripSeparator());
            _monitorRootItem.DropDownItems.Add(offlineItem);
        }
    }

    private void UpdateMenuChecks()
    {
        _headerItem.Text = _coordinator.Provider.DisplayName;

        bool isCityMode = string.Equals(_coordinator.Provider.ProviderId, "kyiv-city", StringComparison.OrdinalIgnoreCase);
        string activeQueue = _settingsService.Current.SubQueue;

        _subQueueRootItem.Text = isCityMode
            ? "Область: обрати групу (Крем)"
            : $"Область: Група ({activeQueue})";

        foreach (var (queue, item) in _subQueueItems)
        {
            item.Checked = !isCityMode && string.Equals(queue, activeQueue, StringComparison.Ordinal);
        }

        var savedAddr = _settingsService.GetSavedCityAddress();
        _cityAddressItem.Checked = isCityMode;
        _cityAddressItem.Text = isCityMode && savedAddr is not null
            ? $"м. Київ: {ShortAddressFormatter.FormatCompactTaskbarLabel(savedAddr.StreetName, savedAddr.HouseName)} (змінити...)"
            : "м. Київ: обрати за адресою...";

        RebuildMonitorSubmenu();

        _showGreenIconItem.Checked = _settingsService.Current.ShowIconOnPowerOn;
        _showYellowIconItem.Checked = _settingsService.Current.ShowIconOnOutageSoon;
        _showRedIconItem.Checked = _settingsService.Current.ShowIconOnPowerOff;

        _toastToggleItem.Checked = _settingsService.Current.EnableToastNotifications;
        _autoStartItem.Checked = _autoStartService.IsEnabled();
        _dragModeItem.Checked = _viewModel.IsDragMode;
        _refreshNowItem.Enabled = !_coordinator.IsRefreshing;
        _refreshNowItem.Text = _coordinator.IsRefreshing ? "Оновлення..." : "Оновити зараз";
    }

    private void SyncTrayState()
    {
        var snap = _coordinator.CurrentSnapshot;

        if (_renderedIconState != snap.IndicatorState)
        {
            UpdateIcon(snap.IndicatorState);
            _renderedIconState = snap.IndicatorState;
        }

        string prefix = _coordinator.Provider.ShortBadgePrefix;
        string rawTooltip = $"{prefix} {snap.SubQueue}: {snap.Headline} ({snap.Subtitle})";
        _notifyIcon.Text = rawTooltip.Length <= 63 ? rawTooltip : rawTooltip[..63];
        UpdateMenuChecks();
    }

    private void UpdateIcon(PowerIndicatorState state)
    {
        Color bgColor = state switch
        {
            PowerIndicatorState.PowerOn => Color.FromArgb(34, 197, 94),
            PowerIndicatorState.OutageSoon => Color.FromArgb(245, 158, 11),
            PowerIndicatorState.PowerOff => Color.FromArgb(239, 68, 68),
            _ => Color.FromArgb(100, 116, 139)
        };

        using var bitmap = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(bitmap))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);

            using var path = CreateRoundedRect(new RectangleF(2.5f, 2.5f, 27f, 27f), 8f);
            using var fillBrush = new SolidBrush(bgColor);
            g.FillPath(fillBrush, path);

            using var ringPen = new Pen(Color.FromArgb(110, 255, 255, 255), 1.5f);
            g.DrawPath(ringPen, path);

            PointF[] bolt =
            [
                new(18.5f, 6.5f),
                new(10.0f, 17.0f),
                new(15.5f, 17.0f),
                new(13.2f, 25.5f),
                new(22.0f, 14.5f),
                new(16.5f, 14.5f)
            ];
            using var boltBrush = new SolidBrush(Color.White);
            g.FillPolygon(boltBrush, bolt);
        }

        IntPtr newHandle = bitmap.GetHicon();
        using var tempIcon = Icon.FromHandle(newHandle);
        _notifyIcon.Icon = (Icon)tempIcon.Clone();

        if (_currentIconHandle != IntPtr.Zero)
        {
            Win32Interop.DestroyIcon(_currentIconHandle);
        }
        _currentIconHandle = newHandle;
    }

    private static GraphicsPath CreateRoundedRect(RectangleF bounds, float radius)
    {
        float diameter = radius * 2f;
        var path = new GraphicsPath();
        path.AddArc(bounds.X, bounds.Y, diameter, diameter, 180, 90);
        path.AddArc(bounds.Right - diameter, bounds.Y, diameter, diameter, 270, 90);
        path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();
        return path;
    }

    public void Dispose()
    {
        _menuWatchdogTimer.Stop();
        _menuWatchdogTimer.Dispose();
        UninstallMenuHooks();
        _menuOwnerWindow.DestroyHandle();

        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        _contextMenu.Dispose();

        if (_currentIconHandle != IntPtr.Zero)
        {
            Win32Interop.DestroyIcon(_currentIconHandle);
            _currentIconHandle = IntPtr.Zero;
        }
    }

    private sealed class MenuOwnerNativeWindow : NativeWindow
    {
        private readonly Action _onDeactivated;

        public MenuOwnerNativeWindow(Action onDeactivated)
        {
            _onDeactivated = onDeactivated;
            var cp = new CreateParams
            {
                Caption = string.Empty,
                X = -32000,
                Y = -32000,
                Width = 1,
                Height = 1,
                Style = unchecked((int)0x80000000),
                ExStyle = (int)Win32Interop.WS_EX_TOOLWINDOW
            };
            CreateHandle(cp);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Win32Interop.WM_ACTIVATE && (m.WParam.ToInt64() & 0xFFFF) == 0)
            {
                _onDeactivated();
            }
            else if (m.Msg == Win32Interop.WM_ACTIVATEAPP && m.WParam == IntPtr.Zero)
            {
                _onDeactivated();
            }
            else if (m.Msg == Win32Interop.WM_CANCELMODE)
            {
                _onDeactivated();
            }

            base.WndProc(ref m);
        }
    }

    private sealed class DarkWin11MenuRenderer() : ToolStripProfessionalRenderer(new DarkWin11ColorTable())
    {
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled
                ? Color.FromArgb(243, 244, 246)
                : Color.FromArgb(125, 211, 252);
            base.OnRenderItemText(e);
        }

        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            e.ArrowColor = Color.FromArgb(209, 213, 219);
            base.OnRenderArrow(e);
        }
    }

    private sealed class DarkWin11ColorTable : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground => Color.FromArgb(30, 33, 40);
        public override Color ImageMarginGradientBegin => Color.FromArgb(30, 33, 40);
        public override Color ImageMarginGradientMiddle => Color.FromArgb(30, 33, 40);
        public override Color ImageMarginGradientEnd => Color.FromArgb(30, 33, 40);
        public override Color MenuBorder => Color.FromArgb(62, 68, 82);
        public override Color MenuItemBorder => Color.FromArgb(75, 85, 99);
        public override Color MenuItemSelected => Color.FromArgb(52, 58, 70);
        public override Color MenuItemSelectedGradientBegin => Color.FromArgb(52, 58, 70);
        public override Color MenuItemSelectedGradientEnd => Color.FromArgb(52, 58, 70);
        public override Color MenuItemPressedGradientBegin => Color.FromArgb(42, 47, 58);
        public override Color MenuItemPressedGradientEnd => Color.FromArgb(42, 47, 58);
        public override Color CheckBackground => Color.FromArgb(37, 99, 235);
        public override Color CheckSelectedBackground => Color.FromArgb(59, 130, 246);
        public override Color CheckPressedBackground => Color.FromArgb(29, 78, 216);
        public override Color SeparatorDark => Color.FromArgb(55, 62, 74);
        public override Color SeparatorLight => Color.FromArgb(55, 62, 74);
    }
}
