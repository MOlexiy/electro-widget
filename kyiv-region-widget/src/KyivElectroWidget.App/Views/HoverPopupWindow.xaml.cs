using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media.Animation;
using KyivElectroWidget.App.Interop;
using KyivElectroWidget.App.ViewModels;

namespace KyivElectroWidget.App.Views;

public partial class HoverPopupWindow : Window
{
    private readonly WidgetViewModel _viewModel;
    private IntPtr _hwnd;

    public IntPtr Hwnd => _hwnd != IntPtr.Zero ? _hwnd : (_hwnd = new WindowInteropHelper(this).Handle);

    public Action? RequestHoverEnter { get; set; }
    public Action? RequestHoverLeave { get; set; }
    public Action? RequestManageLocations { get; set; }

    public TaskbarWidgetWindow? AnchorWidget { get; set; }

    public HoverPopupWindow(WidgetViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = _viewModel;

        SizeChanged += (_, _) => RepositionIfVisible();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        _hwnd = new WindowInteropHelper(this).Handle;
        Win32Interop.ApplyToolWindowStyle(this, noActivate: true);
    }

    public void ShowAboveWidget(TaskbarWidgetWindow widget)
    {
        AnchorWidget = widget;
        _viewModel.SetPopupOpen(true);

        if (!IsVisible)
        {
            Opacity = 0;
            Show();
        }

        UpdateLayout();
        PositionAboveWidget(widget);

        var fadeIn = new DoubleAnimation(1.0, TimeSpan.FromMilliseconds(130))
        {
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
        };
        var slideUp = new DoubleAnimation(6.0, 0.0, TimeSpan.FromMilliseconds(140))
        {
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
        };

        BeginAnimation(OpacityProperty, fadeIn);
        SlideTransform.BeginAnimation(System.Windows.Media.TranslateTransform.YProperty, slideUp);
    }

    public void HidePopup()
    {
        if (!IsVisible)
            return;

        BeginAnimation(OpacityProperty, null);
        SlideTransform.BeginAnimation(System.Windows.Media.TranslateTransform.YProperty, null);
        Hide();
        _viewModel.SetPopupOpen(false);
    }

    private void RepositionIfVisible()
    {
        if (IsVisible && AnchorWidget is not null)
        {
            PositionAboveWidget(AnchorWidget);
        }
    }

    private void PositionAboveWidget(TaskbarWidgetWindow widget)
    {
        if (!widget.TryGetCurrentResolvedMonitor(out var target) ||
            !Win32Interop.GetWindowRect(widget.Hwnd, out var widgetPhys))
        {
            return;
        }

        double popupDipW = ActualWidth > 0 ? ActualWidth : Width;
        double popupDipH = ActualHeight > 0 ? ActualHeight : 260.0;

        int popupPhysW = (int)Math.Round(popupDipW * target.DpiScaleX);
        int popupPhysH = (int)Math.Round(popupDipH * target.DpiScaleY);
        int edgePadPx = (int)Math.Round(4.0 * target.DpiScaleX);
        int shadowOverlapPx = (int)Math.Round(4.0 * target.DpiScaleY);

        var trayPhys = target.TaskbarRect;
        var monPhys = target.MonitorRect;
        bool isVerticalTaskbar = trayPhys.Height > trayPhys.Width;

        int targetPhysX;
        int targetPhysY;

        if (isVerticalTaskbar)
        {
            bool isLeftTaskbar = trayPhys.Left <= monPhys.Left + edgePadPx;
            targetPhysX = isLeftTaskbar
                ? trayPhys.Right - shadowOverlapPx
                : trayPhys.Left - popupPhysW + shadowOverlapPx;

            int widgetCenterY = widgetPhys.Top + (widgetPhys.Height / 2);
            int minY = monPhys.Top + edgePadPx;
            int maxY = Math.Max(minY, monPhys.Bottom - popupPhysH - edgePadPx);
            targetPhysY = Math.Clamp(widgetCenterY - (popupPhysH / 2), minY, maxY);
        }
        else
        {
            int widgetCenterX = widgetPhys.Left + (widgetPhys.Width / 2);
            int minX = monPhys.Left + edgePadPx;
            int maxX = Math.Max(minX, monPhys.Right - popupPhysW - edgePadPx);
            targetPhysX = Math.Clamp(widgetCenterX - (popupPhysW / 2), minX, maxX);

            bool isTopTaskbar = trayPhys.Top <= monPhys.Top + edgePadPx &&
                                trayPhys.Bottom < monPhys.Top + (monPhys.Height / 2);
            targetPhysY = isTopTaskbar
                ? trayPhys.Bottom - shadowOverlapPx
                : trayPhys.Top - popupPhysH + shadowOverlapPx;
        }

        Win32Interop.MoveAndEnsureTopmost(Hwnd, targetPhysX, targetPhysY);
    }

    private void Window_OnMouseEnter(object sender, System.Windows.Input.MouseEventArgs e) =>
        RequestHoverEnter?.Invoke();

    private void Window_OnMouseLeave(object sender, System.Windows.Input.MouseEventArgs e) =>
        RequestHoverLeave?.Invoke();

    private async void RefreshButton_OnClick(object sender, RoutedEventArgs e)
    {
        RefreshButton.IsEnabled = false;
        try
        {
            await _viewModel.TriggerManualRefreshAsync();
        }
        finally
        {
            RefreshButton.IsEnabled = true;
        }
    }

    private void ManageLocationsButton_OnClick(object sender, RoutedEventArgs e)
    {
        RequestManageLocations?.Invoke();
    }

    private void LocationChip_OnClick(object sender, MouseButtonEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string locationId } && !string.IsNullOrWhiteSpace(locationId))
        {
            _viewModel.SelectSavedLocation(locationId);
            e.Handled = true;
        }
    }

    private void DismissDiffButton_OnClick(object sender, RoutedEventArgs e) =>
        _viewModel.DismissDiffBanner();

    private void AllDayFilter_OnClick(object sender, MouseButtonEventArgs e)
    {
        _viewModel.SetFilterMode(onlyRemaining: false);
        e.Handled = true;
    }

    private void RemainingDayFilter_OnClick(object sender, MouseButtonEventArgs e)
    {
        _viewModel.SetFilterMode(onlyRemaining: true);
        e.Handled = true;
    }
}
