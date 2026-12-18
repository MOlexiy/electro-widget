using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using CherkasyElectroWidget.App.Interop;
using CherkasyElectroWidget.App.ViewModels;
using CherkasyElectroWidget.Core.Models;

namespace CherkasyElectroWidget.App.Services;

public sealed class TrayIconService : IDisposable
{
    private readonly ScheduleCoordinator _coordinator;
    private readonly SettingsService _settingsService;
    private readonly AutoStartService _autoStartService;
    private readonly WidgetViewModel _viewModel;
    private readonly Action _onTogglePopupRequested;
    private readonly Action _onExitRequested;

    private readonly NotifyIcon _notifyIcon;
    private readonly ContextMenuStrip _contextMenu;
    private readonly ToolStripMenuItem _subQueueRootItem;
    private readonly Dictionary<string, ToolStripMenuItem> _subQueueItems = new(StringComparer.Ordinal);
    private readonly ToolStripMenuItem _refreshNowItem;
    private readonly ToolStripMenuItem _autoStartItem;
    private readonly ToolStripMenuItem _dragModeItem;

    private IntPtr _currentIconHandle = IntPtr.Zero;
    private PowerIndicatorState? _renderedIconState;

    public TrayIconService(
        ScheduleCoordinator coordinator,
        SettingsService settingsService,
        AutoStartService autoStartService,
        WidgetViewModel viewModel,
        Action onTogglePopupRequested,
        Action onExitRequested)
    {
        _coordinator = coordinator;
        _settingsService = settingsService;
        _autoStartService = autoStartService;
        _viewModel = viewModel;
        _onTogglePopupRequested = onTogglePopupRequested;
        _onExitRequested = onExitRequested;

        _contextMenu = new ContextMenuStrip
        {
            Renderer = new DarkWin11MenuRenderer(),
            BackColor = Color.FromArgb(30, 33, 40),
            ForeColor = Color.FromArgb(243, 244, 246),
            Font = new Font("Segoe UI", 9.5f, FontStyle.Regular),
            ShowImageMargin = true
        };

        _subQueueRootItem = new ToolStripMenuItem("Підчерга");
        foreach (string queue in SubQueueId.All)
        {
            var item = new ToolStripMenuItem($"Черга {queue}")
            {
                ForeColor = Color.FromArgb(243, 244, 246),
                BackColor = Color.FromArgb(30, 33, 40)
            };
            string captured = queue;
            item.Click += (_, _) => _coordinator.SetSubQueue(captured);
            _subQueueItems[queue] = item;
            _subQueueRootItem.DropDownItems.Add(item);
        }
        if (_subQueueRootItem.DropDown is ToolStripDropDownMenu subDropDown)
        {
            subDropDown.BackColor = Color.FromArgb(30, 33, 40);
            subDropDown.ForeColor = Color.FromArgb(243, 244, 246);
            subDropDown.Renderer = _contextMenu.Renderer;
        }

        _refreshNowItem = new ToolStripMenuItem("Оновити зараз");
        _refreshNowItem.Click += async (_, _) => await _coordinator.RefreshFromTelegramAsync();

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

        var exitItem = new ToolStripMenuItem("Вихід");
        exitItem.Click += (_, _) => _onExitRequested();

        _contextMenu.Items.Add(_subQueueRootItem);
        _contextMenu.Items.Add(_refreshNowItem);
        _contextMenu.Items.Add(new ToolStripSeparator());
        _contextMenu.Items.Add(_autoStartItem);
        _contextMenu.Items.Add(_dragModeItem);
        _contextMenu.Items.Add(new ToolStripSeparator());
        _contextMenu.Items.Add(exitItem);

        _contextMenu.Opening += (_, _) => UpdateMenuChecks();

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
        _contextMenu.Show(Control.MousePosition);
    }

    private void UpdateMenuChecks()
    {
        string activeQueue = _settingsService.Current.SubQueue;
        _subQueueRootItem.Text = $"Підчерга ({activeQueue})";

        foreach (var (queue, item) in _subQueueItems)
        {
            item.Checked = string.Equals(queue, activeQueue, StringComparison.Ordinal);
        }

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

        // NotifyIcon.Text max length is 63 chars in WinForms
        string rawTooltip = $"ГПВ {snap.SubQueue}: {snap.Headline} ({snap.Subtitle})";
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

            using var circleBrush = new SolidBrush(bgColor);
            g.FillEllipse(circleBrush, 2, 2, 28, 28);

            using var ringPen = new Pen(Color.FromArgb(90, 255, 255, 255), 1.5f);
            g.DrawEllipse(ringPen, 2.5f, 2.5f, 27f, 27f);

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

    public void Dispose()
    {
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        _contextMenu.Dispose();

        if (_currentIconHandle != IntPtr.Zero)
        {
            Win32Interop.DestroyIcon(_currentIconHandle);
            _currentIconHandle = IntPtr.Zero;
        }
    }

    private sealed class DarkWin11MenuRenderer() : ToolStripProfessionalRenderer(new DarkWin11ColorTable())
    {
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled
                ? Color.FromArgb(243, 244, 246)
                : Color.FromArgb(130, 138, 150);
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
