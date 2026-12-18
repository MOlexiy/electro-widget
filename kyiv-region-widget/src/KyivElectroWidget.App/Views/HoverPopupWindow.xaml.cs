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

    public IntPtr Hwnd => new WindowInteropHelper(this).Handle;

    public Action? RequestHoverEnter { get; set; }
    public Action? RequestHoverLeave { get; set; }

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
        Win32Interop.ApplyToolWindowStyle(this, noActivate: true);
    }

    public void ShowAboveWidget(TaskbarWidgetWindow widget)
    {
        AnchorWidget = widget;

        if (!IsVisible)
        {
            Opacity = 0;
            Show();
        }

        UpdateLayout();
        PositionAboveWidget(widget);
        Win32Interop.EnsureTopmostAboveTaskbar(this);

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
        Hide();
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
        Rect trayDip = widget.GetCurrentTaskbarDipRect();
        var workArea = SystemParameters.WorkArea;

        double popupWidth = ActualWidth > 0 ? ActualWidth : Width;
        double popupHeight = ActualHeight > 0 ? ActualHeight : 260;

        bool isVerticalTaskbar = trayDip.Height > trayDip.Width;
        if (isVerticalTaskbar)
        {
            bool isLeftTaskbar = trayDip.Left <= workArea.Left + 4;
            Left = isLeftTaskbar
                ? trayDip.Right - 4.0
                : trayDip.Left - popupWidth + 4.0;

            double widgetCenterY = widget.Top + (widget.ActualHeight / 2.0);
            double minTop = workArea.Top + 4.0;
            double maxTop = Math.Max(minTop, workArea.Bottom - popupHeight - 4.0);
            Top = Math.Clamp(widgetCenterY - (popupHeight / 2.0), minTop, maxTop);
            return;
        }

        double widgetCenterX = widget.Left + (widget.ActualWidth / 2.0);
        double targetLeft = widgetCenterX - (popupWidth / 2.0);

        double minLeft = Math.Min(workArea.Left, trayDip.Left) + 2.0;
        double maxLeft = Math.Max(minLeft, Math.Max(workArea.Right, trayDip.Right) - popupWidth - 2.0);
        Left = Math.Clamp(targetLeft, minLeft, maxLeft);

        bool isTopTaskbar = trayDip.Top <= workArea.Top + 4 && trayDip.Bottom < workArea.Bottom / 2;
        Top = isTopTaskbar
            ? trayDip.Bottom - 4.0
            : trayDip.Top - popupHeight + 4.0;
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
