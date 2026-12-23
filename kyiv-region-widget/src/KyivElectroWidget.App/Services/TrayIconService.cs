using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using KyivElectroWidget.App.Interop;
using KyivElectroWidget.App.ViewModels;
using KyivElectroWidget.Core.Models;
using KyivElectroWidget.Core.Regions;

namespace KyivElectroWidget.App.Services;

public sealed class TrayIconService : IDisposable
{
    private readonly ScheduleCoordinator _coordinator;
    private readonly SettingsService _settingsService;
    private readonly AutoStartService _autoStartService;
    private readonly WidgetViewModel _viewModel;
    private readonly Action _onTogglePopupRequested;
    private readonly Action _onManageLocationsRequested;
    private readonly Action _onMonitorChanged;
    private readonly Action _onResetPositionRequested;
    private readonly Action _onExitRequested;
    private readonly Func<IntPtr> _getOwnerHwnd;
    private readonly Action _onPrepareOwnerForMenu;
    private readonly Action _onRestoreOwnerAfterMenu;

    private readonly NotifyIcon _notifyIcon;
    private readonly ContextMenuStrip _contextMenu;
    private readonly ToolStripMenuItem _headerItem;
    private readonly ToolStripMenuItem _savedLocationsRootItem;
    private readonly ToolStripMenuItem _primaryRegionRootItem;
    private readonly ToolStripMenuItem _monitorRootItem;
    private readonly ToolStripMenuItem _iconVisibilityRootItem;
    private readonly ToolStripMenuItem _showGreenIconItem;
    private readonly ToolStripMenuItem _showYellowIconItem;
    private readonly ToolStripMenuItem _showRedIconItem;
    private readonly ToolStripMenuItem _refreshNowItem;
    private readonly ToolStripMenuItem _toastToggleItem;
    private readonly ToolStripMenuItem _autoStartItem;
    private readonly ToolStripMenuItem _dragModeItem;

    private readonly System.Windows.Forms.Timer _menuWatchdogTimer;

    private IntPtr _expectedForegroundHwnd = IntPtr.Zero;
    private PowerIndicatorState? _renderedIconState;

    public NotifyIcon NotifyIcon => _notifyIcon;

    public TrayIconService(
        ScheduleCoordinator coordinator,
        SettingsService settingsService,
        AutoStartService autoStartService,
        WidgetViewModel viewModel,
        Action onTogglePopupRequested,
        Action onManageLocationsRequested,
        Action onMonitorChanged,
        Action onResetPositionRequested,
        Action onExitRequested,
        Func<IntPtr> getOwnerHwnd,
        Action onPrepareOwnerForMenu,
        Action onRestoreOwnerAfterMenu)
    {
        _coordinator = coordinator;
        _settingsService = settingsService;
        _autoStartService = autoStartService;
        _viewModel = viewModel;
        _onTogglePopupRequested = onTogglePopupRequested;
        _onManageLocationsRequested = onManageLocationsRequested;
        _onMonitorChanged = onMonitorChanged;
        _onResetPositionRequested = onResetPositionRequested;
        _onExitRequested = onExitRequested;
        _getOwnerHwnd = getOwnerHwnd;
        _onPrepareOwnerForMenu = onPrepareOwnerForMenu;
        _onRestoreOwnerAfterMenu = onRestoreOwnerAfterMenu;

        _menuWatchdogTimer = new System.Windows.Forms.Timer { Interval = 80 };
        _menuWatchdogTimer.Tick += (_, _) =>
        {
            if (_contextMenu is not { Visible: true })
            {
                _menuWatchdogTimer.Stop();
                return;
            }

            IntPtr fg = Win32Interop.GetForegroundWindow();
            IntPtr ownerHwnd = _getOwnerHwnd();
            if (fg != IntPtr.Zero &&
                fg != _expectedForegroundHwnd &&
                fg != ownerHwnd &&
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

        _headerItem = new ToolStripMenuItem($"ElectroWidget v3.0 • {_coordinator.Provider.DisplayName}")
        {
            Enabled = false
        };

        _savedLocationsRootItem = new ToolStripMenuItem("Мої локації");
        StyleSubDropDown(_savedLocationsRootItem);

        _primaryRegionRootItem = new ToolStripMenuItem("Основна локація");
        StyleSubDropDown(_primaryRegionRootItem);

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
        _contextMenu.Items.Add(_savedLocationsRootItem);
        _contextMenu.Items.Add(_primaryRegionRootItem);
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
        _onPrepareOwnerForMenu();
        IntPtr ownerHwnd = _getOwnerHwnd();
        if (ownerHwnd != IntPtr.Zero)
        {
            _expectedForegroundHwnd = ownerHwnd;
            Win32Interop.SetForegroundWindow(ownerHwnd);
        }

        _contextMenu.Show(Control.MousePosition);

        if (ownerHwnd != IntPtr.Zero)
        {
            Win32Interop.PostMessage(ownerHwnd, Win32Interop.WM_NULL, IntPtr.Zero, IntPtr.Zero);
        }
    }

    public void CloseContextMenu()
    {
        if (_contextMenu.Visible)
        {
            _contextMenu.Close(ToolStripDropDownCloseReason.AppFocusChange);
        }
    }

    private void OnContextMenuOpened()
    {
        IntPtr fg = Win32Interop.GetForegroundWindow();
        if (fg != IntPtr.Zero)
        {
            _expectedForegroundHwnd = fg;
        }
        _menuWatchdogTimer.Start();
    }

    private void OnContextMenuClosed()
    {
        _menuWatchdogTimer.Stop();
        _expectedForegroundHwnd = IntPtr.Zero;
        _onRestoreOwnerAfterMenu();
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

    private static void DisposeAndClearItems(ToolStripItemCollection items)
    {
        if (items.Count == 0)
            return;

        var snapshot = new ToolStripItem[items.Count];
        items.CopyTo(snapshot, 0);
        items.Clear();

        foreach (var item in snapshot)
        {
            if (item is ToolStripDropDownItem dropDownItem && dropDownItem.HasDropDownItems)
            {
                DisposeAndClearItems(dropDownItem.DropDownItems);
            }
            item.Dispose();
        }
    }

    private void RebuildSavedLocationsSubmenu()
    {
        DisposeAndClearItems(_savedLocationsRootItem.DropDownItems);

        var locations = _settingsService.Current.SavedLocations;
        string? activeId = _settingsService.Current.ActiveLocationId;

        foreach (var loc in locations)
        {
            var item = CreateStyledSubItem(loc.ListTitle);
            item.Checked = string.Equals(loc.Id, activeId, StringComparison.OrdinalIgnoreCase);
            string capturedId = loc.Id;
            item.Click += (_, _) => _ = _coordinator.ActivateSavedLocationAsync(capturedId);
            _savedLocationsRootItem.DropDownItems.Add(item);
        }

        if (locations.Count > 0)
        {
            _savedLocationsRootItem.DropDownItems.Add(new ToolStripSeparator());
        }

        var manageItem = CreateStyledSubItem("+ Додати / керувати локаціями (вся Україна)...");
        manageItem.Click += (_, _) => _onManageLocationsRequested();
        _savedLocationsRootItem.DropDownItems.Add(manageItem);
    }

    private void RebuildPrimaryRegionSubmenu()
    {
        DisposeAndClearItems(_primaryRegionRootItem.DropDownItems);

        var primaryLoc = _settingsService.GetPrimaryLocation();
        string primaryProviderId = primaryLoc?.ProviderId ?? _coordinator.Provider.ProviderId;
        string primaryQueue = primaryLoc?.SubQueue ?? _settingsService.Current.SubQueue;
        var primaryRegion = RegionCatalog.GetById(primaryProviderId);

        _primaryRegionRootItem.Text = $"Основна: {primaryRegion.ShortBadgePrefix} {primaryQueue}";

        if (primaryRegion.AvailableQueues.Count <= 18)
        {
            var quickQueueRoot = CreateStyledSubItem($"Змінити чергу ({primaryRegion.ShortBadgePrefix}: {primaryQueue})");
            foreach (string queue in primaryRegion.AvailableQueues)
            {
                var qItem = CreateStyledSubItem($"{primaryRegion.QueueUnitSingular} {queue}");
                qItem.Checked = string.Equals(queue, primaryQueue, StringComparison.Ordinal);
                string capturedProvider = primaryRegion.ProviderId;
                string capturedQueue = queue;
                qItem.Click += (_, _) => _coordinator.SetPrimaryStandardQueue(capturedProvider, capturedQueue);
                quickQueueRoot.DropDownItems.Add(qItem);
            }
            StyleSubDropDown(quickQueueRoot);
            _primaryRegionRootItem.DropDownItems.Add(quickQueueRoot);
        }

        if (primaryRegion.YasnoAddress is not null)
        {
            var addrItem = CreateStyledSubItem($"Обрати за адресою ({primaryRegion.ShortBadgePrefix})...");
            addrItem.Click += (_, _) => _onManageLocationsRequested();
            _primaryRegionRootItem.DropDownItems.Add(addrItem);
        }

        _primaryRegionRootItem.DropDownItems.Add(new ToolStripSeparator());

        var allRegionsRoot = CreateStyledSubItem($"Обрати регіон України ({RegionCatalog.All.Count})");
        foreach (var reg in RegionCatalog.All)
        {
            bool isCurrentPrimaryRegion = string.Equals(reg.ProviderId, primaryRegion.ProviderId, StringComparison.OrdinalIgnoreCase);
            var regItem = CreateStyledSubItem(reg.PickerTitle);
            regItem.Checked = isCurrentPrimaryRegion;

            if (reg.AvailableQueues.Count <= 18)
            {
                if (reg.YasnoAddress is not null)
                {
                    var byAddrItem = CreateStyledSubItem("Пошук за адресою...");
                    byAddrItem.Click += (_, _) => _onManageLocationsRequested();
                    regItem.DropDownItems.Add(byAddrItem);
                    regItem.DropDownItems.Add(new ToolStripSeparator());
                }

                foreach (string queue in reg.AvailableQueues)
                {
                    var qItem = CreateStyledSubItem($"{reg.QueueUnitSingular} {queue}");
                    qItem.Checked = isCurrentPrimaryRegion && string.Equals(queue, primaryQueue, StringComparison.Ordinal);
                    string capturedProvider = reg.ProviderId;
                    string capturedQueue = queue;
                    qItem.Click += (_, _) => _coordinator.SetPrimaryStandardQueue(capturedProvider, capturedQueue);
                    regItem.DropDownItems.Add(qItem);
                }
                StyleSubDropDown(regItem);
            }
            else
            {
                regItem.Click += (_, _) => _onManageLocationsRequested();
            }

            allRegionsRoot.DropDownItems.Add(regItem);
        }

        StyleSubDropDown(allRegionsRoot);
        _primaryRegionRootItem.DropDownItems.Add(allRegionsRoot);
    }

    private void RebuildMonitorSubmenu()
    {
        DisposeAndClearItems(_monitorRootItem.DropDownItems);

        string? preferredId = _settingsService.Current.PreferredMonitorId;
        bool isAuto = string.IsNullOrWhiteSpace(preferredId);

        var autoItem = CreateStyledSubItem("Авто (Основний монітор)");
        autoItem.Checked = isAuto;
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

            var monItem = CreateStyledSubItem(label);
            monItem.Checked = isSelected;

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
        _headerItem.Text = $"ElectroWidget v3.1.5 • {_coordinator.Provider.DisplayName}";

        var activeLoc = _settingsService.GetActiveLocation();
        _savedLocationsRootItem.Text = activeLoc is not null
            ? $"Мої локації ({activeLoc.ChipTitle})"
            : "Мої локації (додати...)";
        RebuildSavedLocationsSubmenu();
        RebuildPrimaryRegionSubmenu();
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

        var activeLoc = _settingsService.GetActiveLocation();
        string label = activeLoc is not null
            ? activeLoc.ChipTitle
            : $"{_coordinator.Provider.ShortBadgePrefix} {snap.SubQueue}";
        string rawTooltip = $"{label}: {snap.Headline} ({snap.Subtitle})";
        _notifyIcon.Text = rawTooltip.Length <= 63 ? rawTooltip : rawTooltip[..63];

        // Only refresh menu items if the context menu is currently open; otherwise
        // they are lazily rebuilt on Opening / ShowContextMenuAtCursor to avoid
        // leaking hundreds of WinForms ToolStripDropDown controls in the background.
        if (_contextMenu.Visible)
        {
            UpdateMenuChecks();
        }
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
        try
        {
            using var tempIcon = Icon.FromHandle(newHandle);
            var clonedIcon = (Icon)tempIcon.Clone();
            var previousIcon = _notifyIcon.Icon;
            _notifyIcon.Icon = clonedIcon;
            previousIcon?.Dispose();
        }
        finally
        {
            Win32Interop.DestroyIcon(newHandle);
        }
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

        _notifyIcon.Visible = false;
        _notifyIcon.Icon?.Dispose();
        _notifyIcon.Dispose();
        DisposeAndClearItems(_savedLocationsRootItem.DropDownItems);
        DisposeAndClearItems(_primaryRegionRootItem.DropDownItems);
        DisposeAndClearItems(_monitorRootItem.DropDownItems);
        _contextMenu.Dispose();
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
