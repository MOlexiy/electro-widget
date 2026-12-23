using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Windows.Media;
using KyivElectroWidget.App.Interop;
using KyivElectroWidget.App.Services;
using KyivElectroWidget.Core.Models;
using KyivElectroWidget.Core.Regions;
using KyivElectroWidget.Core.Services;

namespace KyivElectroWidget.App.ViewModels;

public sealed class LocationChipItem
{
    public required string LocationId { get; init; }
    public required string Title { get; init; }
    public required string ToolTipText { get; init; }
    public required bool IsActive { get; init; }
    public required System.Windows.Media.Brush StatusDotBrush { get; init; }
    public required System.Windows.Media.Brush ChipBackground { get; init; }
    public required System.Windows.Media.Brush ChipBorder { get; init; }
    public required System.Windows.Media.Brush ChipForeground { get; init; }
}

public sealed class IntervalDisplayItem
{
    public required string TimeRange { get; init; }
    public required string DurationText { get; init; }
    public required string BadgeText { get; init; }
    public required double RowOpacity { get; init; }
    public required System.Windows.Media.Brush CardBackground { get; init; }
    public required System.Windows.Media.Brush CardBorder { get; init; }
    public required System.Windows.Media.Brush TimeForeground { get; init; }
    public required System.Windows.Media.Brush BadgeBackground { get; init; }
    public required System.Windows.Media.Brush BadgeForeground { get; init; }
    public required System.Windows.Media.Brush DotBrush { get; init; }
}

public sealed class WidgetViewModel : INotifyPropertyChanged
{
    private static readonly string[] UkrainianMonthsGenitive =
    [
        "", "січня", "лютого", "березня", "квітня", "травня", "червня",
        "липня", "серпня", "вересня", "жовтня", "листопада", "грудня"
    ];

    private static readonly SolidColorBrush GreenBrush = FreezeBrush(0x22, 0xC5, 0x5E);
    private static readonly SolidColorBrush YellowBrush = FreezeBrush(0xF5, 0x9E, 0x0B);
    private static readonly SolidColorBrush RedBrush = FreezeBrush(0xEF, 0x44, 0x44);
    private static readonly SolidColorBrush GrayBrush = FreezeBrush(0x94, 0xA3, 0xB8);

    private static readonly SolidColorBrush DarkThemePrimaryText = FreezeBrush(0xF3, 0xF4, 0xF6);
    private static readonly SolidColorBrush DarkThemeSubtitleText = FreezeBrush(0xB8, 0xC0, 0xCC);
    private static readonly SolidColorBrush DarkThemeWarningSubtitleText = FreezeBrush(0xFB, 0xBF, 0x24);
    private static readonly SolidColorBrush DarkThemeHoverBg = FreezeBrush(0x20, 0xFF, 0xFF, 0xFF);
    private static readonly SolidColorBrush DarkThemeHoverBorder = FreezeBrush(0x2E, 0xFF, 0xFF, 0xFF);
    private static readonly SolidColorBrush DarkThemeIconCircleBg = FreezeBrush(0x22, 0xFF, 0xFF, 0xFF);
    private static readonly SolidColorBrush DarkThemeIconCircleBorder = FreezeBrush(0x2E, 0xFF, 0xFF, 0xFF);
    private static readonly SolidColorBrush DarkThemeDotStroke = FreezeBrush(0xCC, 0x1C, 0x1F, 0x26);

    private static readonly SolidColorBrush LightThemePrimaryText = FreezeBrush(0x00, 0x00, 0x00);
    private static readonly SolidColorBrush LightThemeSubtitleText = FreezeBrush(0x1F, 0x29, 0x37);
    private static readonly SolidColorBrush LightThemeWarningSubtitleText = FreezeBrush(0xB4, 0x53, 0x09);
    private static readonly SolidColorBrush LightThemeHoverBg = FreezeBrush(0x12, 0x00, 0x00, 0x00);
    private static readonly SolidColorBrush LightThemeHoverBorder = FreezeBrush(0x1F, 0x00, 0x00, 0x00);
    private static readonly SolidColorBrush LightThemeIconCircleBg = FreezeBrush(0x14, 0x00, 0x00, 0x00);
    private static readonly SolidColorBrush LightThemeIconCircleBorder = FreezeBrush(0x22, 0x00, 0x00, 0x00);
    private static readonly SolidColorBrush LightThemeDotStroke = FreezeBrush(0xCC, 0xFF, 0xFF, 0xFF);

    private static readonly SolidColorBrush PowerOnPillBg = FreezeBrush(0x28, 0x22, 0xC5, 0x5E);
    private static readonly SolidColorBrush PowerOnPillBorder = FreezeBrush(0x66, 0x22, 0xC5, 0x5E);
    private static readonly SolidColorBrush PowerOnPillFg = FreezeBrush(0x86, 0xEF, 0xAC);

    private static readonly SolidColorBrush OutageSoonPillBg = FreezeBrush(0x2E, 0xF5, 0x9E, 0x0B);
    private static readonly SolidColorBrush OutageSoonPillBorder = FreezeBrush(0x75, 0xF5, 0x9E, 0x0B);
    private static readonly SolidColorBrush OutageSoonPillFg = FreezeBrush(0xFD, 0xE6, 0x8A);

    private static readonly SolidColorBrush PastCardBg = FreezeBrush(0x12, 0xFF, 0xFF, 0xFF);
    private static readonly SolidColorBrush PastCardBorder = FreezeBrush(0x16, 0xFF, 0xFF, 0xFF);
    private static readonly SolidColorBrush PastTextBrush = FreezeBrush(0x94, 0xA3, 0xB8);
    private static readonly SolidColorBrush PastBadgeBg = FreezeBrush(0x1E, 0xFF, 0xFF, 0xFF);

    private static readonly SolidColorBrush CurrentCardBg = FreezeBrush(0x33, 0xEF, 0x44, 0x44);
    private static readonly SolidColorBrush CurrentCardBorder = FreezeBrush(0x80, 0xEF, 0x44, 0x44);
    private static readonly SolidColorBrush CurrentTextBrush = FreezeBrush(0xFF, 0xFF, 0xFF);
    private static readonly SolidColorBrush CurrentBadgeBg = FreezeBrush(0x45, 0xEF, 0x44, 0x44);
    private static readonly SolidColorBrush CurrentBadgeFg = FreezeBrush(0xFE, 0xCA, 0xCA);

    private static readonly SolidColorBrush FutureCardBg = FreezeBrush(0x1C, 0xFF, 0xFF, 0xFF);
    private static readonly SolidColorBrush FutureCardBorder = FreezeBrush(0x36, 0xFF, 0xFF, 0xFF);
    private static readonly SolidColorBrush FutureTextBrush = FreezeBrush(0xF8, 0xFA, 0xFC);
    private static readonly SolidColorBrush FutureBadgeBg = FreezeBrush(0x28, 0x38, 0xBD, 0xF8);
    private static readonly SolidColorBrush FutureBadgeFg = FreezeBrush(0xBA, 0xE6, 0xFD);
    private static readonly SolidColorBrush FutureDotBrush = FreezeBrush(0x38, 0xBD, 0xF8);

    private static readonly SolidColorBrush ActiveFilterBg = FreezeBrush(0x38, 0x60, 0xA5, 0xFA);
    private static readonly SolidColorBrush ActiveFilterBorder = FreezeBrush(0x80, 0x60, 0xA5, 0xFA);
    private static readonly SolidColorBrush ActiveFilterFg = FreezeBrush(0xFF, 0xFF, 0xFF);
    private static readonly SolidColorBrush InactiveFilterBg = FreezeBrush(0x00, 0x00, 0x00, 0x00);
    private static readonly SolidColorBrush InactiveFilterBorder = FreezeBrush(0x00, 0x00, 0x00, 0x00);
    private static readonly SolidColorBrush InactiveFilterFg = FreezeBrush(0x9C, 0xA3, 0xAF);

    private static readonly SolidColorBrush InactiveChipBg = FreezeBrush(0x16, 0xFF, 0xFF, 0xFF);
    private static readonly SolidColorBrush InactiveChipBorder = FreezeBrush(0x28, 0xFF, 0xFF, 0xFF);
    private static readonly SolidColorBrush InactiveChipFg = FreezeBrush(0xD1, 0xD5, 0xDB);

    private static readonly SolidColorBrush ImprovedBannerBg = FreezeBrush(0x28, 0x22, 0xC5, 0x5E);
    private static readonly SolidColorBrush ImprovedBannerBorder = FreezeBrush(0x70, 0x22, 0xC5, 0x5E);
    private static readonly SolidColorBrush ImprovedBannerTitle = FreezeBrush(0x86, 0xEF, 0xAC);
    private static readonly SolidColorBrush ImprovedBannerBody = FreezeBrush(0xDC, 0xFC, 0xE7);

    private static readonly SolidColorBrush WorsenedBannerBg = FreezeBrush(0x2E, 0xF9, 0x73, 0x16);
    private static readonly SolidColorBrush WorsenedBannerBorder = FreezeBrush(0x7A, 0xFB, 0x92, 0x3C);
    private static readonly SolidColorBrush WorsenedBannerTitle = FreezeBrush(0xFD, 0xBA, 0x74);
    private static readonly SolidColorBrush WorsenedBannerBody = FreezeBrush(0xFF, 0xED, 0xD5);

    private static readonly SolidColorBrush ShiftedBannerBg = FreezeBrush(0x28, 0xF5, 0x9E, 0x0B);
    private static readonly SolidColorBrush ShiftedBannerBorder = FreezeBrush(0x70, 0xF5, 0x9E, 0x0B);
    private static readonly SolidColorBrush ShiftedBannerTitle = FreezeBrush(0xFD, 0xE6, 0x8A);
    private static readonly SolidColorBrush ShiftedBannerBody = FreezeBrush(0xFE, 0xF3, 0xC7);

    private readonly ScheduleCoordinator _coordinator;
    private readonly SettingsService _settingsService;
    private bool _isDragMode;
    private bool _isPopupOpen;
    private bool _isLightTaskbar;

    private string _providerTitle = string.Empty;
    private string _compactBadgeText = "Крем 5.1";
    private string _headline = "Завантаження...";
    private string _subtitle = "очікування даних";
    private System.Windows.Media.Brush _indicatorBrush = GrayBrush;
    private System.Windows.Media.Brush _primaryTextBrush = DarkThemePrimaryText;
    private System.Windows.Media.Brush _subtitleBrush = DarkThemeSubtitleText;
    private System.Windows.Media.Brush _hoverCardBackground = DarkThemeHoverBg;
    private System.Windows.Media.Brush _hoverCardBorder = DarkThemeHoverBorder;
    private System.Windows.Media.Brush _iconCircleBackground = DarkThemeIconCircleBg;
    private System.Windows.Media.Brush _iconCircleBorder = DarkThemeIconCircleBorder;
    private System.Windows.Media.Brush _iconDotStrokeBrush = DarkThemeDotStroke;
    private bool _isStatusIconVisible = true;

    private string _queueHeaderText = "Черга 5.1";
    private string _queueHeaderToolTip = string.Empty;
    private string _statusPillText = "Завантаження";
    private System.Windows.Media.Brush _statusPillBackground = PastBadgeBg;
    private System.Windows.Media.Brush _statusPillBorder = PastCardBorder;
    private System.Windows.Media.Brush _statusPillForeground = PastTextBrush;
    private string _lastSourceUpdateText = "Оновлення графіка...";
    private bool _isRefreshing;

    private IReadOnlyList<LocationChipItem> _savedLocationChips = [];
    private bool _hasDiffBanner;
    private string _diffBannerIcon = "●";
    private string _diffBannerHeadline = string.Empty;
    private string _diffBannerDetails = string.Empty;
    private System.Windows.Media.Brush _diffBannerBackground = ImprovedBannerBg;
    private System.Windows.Media.Brush _diffBannerBorder = ImprovedBannerBorder;
    private System.Windows.Media.Brush _diffBannerTitleForeground = ImprovedBannerTitle;
    private System.Windows.Media.Brush _diffBannerBodyForeground = ImprovedBannerBody;

    private string _todaySectionTitle = "Сьогодні";
    private IReadOnlyList<IntervalDisplayItem> _todayDisplayItems = [];
    private string _todayEmptyMessage = "Завантаження графіка...";

    private bool _hasTomorrowSchedule;
    private string _tomorrowSectionTitle = "На завтра";
    private string _tomorrowPublishedAtText = string.Empty;
    private IReadOnlyList<IntervalDisplayItem> _tomorrowDisplayItems = [];

    public event PropertyChangedEventHandler? PropertyChanged;

    public string ProviderTitle { get => _providerTitle; private set => SetField(ref _providerTitle, value); }
    public string CompactBadgeText { get => _compactBadgeText; private set => SetField(ref _compactBadgeText, value); }
    public bool HasActiveDiffIndicator => HasDiffBanner;

    public string Headline { get => _headline; private set => SetField(ref _headline, value); }
    public string Subtitle { get => _subtitle; private set => SetField(ref _subtitle, value); }
    public System.Windows.Media.Brush IndicatorBrush { get => _indicatorBrush; private set => SetBrush(ref _indicatorBrush, value); }
    public System.Windows.Media.Brush PrimaryTextBrush { get => _primaryTextBrush; private set => SetBrush(ref _primaryTextBrush, value); }
    public System.Windows.Media.Brush SubtitleBrush { get => _subtitleBrush; private set => SetBrush(ref _subtitleBrush, value); }
    public System.Windows.Media.Brush HoverCardBackground { get => _hoverCardBackground; private set => SetBrush(ref _hoverCardBackground, value); }
    public System.Windows.Media.Brush HoverCardBorder { get => _hoverCardBorder; private set => SetBrush(ref _hoverCardBorder, value); }
    public System.Windows.Media.Brush IconCircleBackground { get => _iconCircleBackground; private set => SetBrush(ref _iconCircleBackground, value); }
    public System.Windows.Media.Brush IconCircleBorder { get => _iconCircleBorder; private set => SetBrush(ref _iconCircleBorder, value); }
    public System.Windows.Media.Brush IconDotStrokeBrush { get => _iconDotStrokeBrush; private set => SetBrush(ref _iconDotStrokeBrush, value); }
    public bool IsStatusIconVisible { get => _isStatusIconVisible; private set => SetField(ref _isStatusIconVisible, value); }

    public string QueueHeaderText { get => _queueHeaderText; private set => SetField(ref _queueHeaderText, value); }
    public string QueueHeaderToolTip { get => _queueHeaderToolTip; private set => SetField(ref _queueHeaderToolTip, value); }
    public string StatusPillText { get => _statusPillText; private set => SetField(ref _statusPillText, value); }
    public System.Windows.Media.Brush StatusPillBackground { get => _statusPillBackground; private set => SetBrush(ref _statusPillBackground, value); }
    public System.Windows.Media.Brush StatusPillBorder { get => _statusPillBorder; private set => SetBrush(ref _statusPillBorder, value); }
    public System.Windows.Media.Brush StatusPillForeground { get => _statusPillForeground; private set => SetBrush(ref _statusPillForeground, value); }

    public string LastSourceUpdateText { get => _lastSourceUpdateText; private set => SetField(ref _lastSourceUpdateText, value); }
    public bool IsRefreshing { get => _isRefreshing; private set => SetField(ref _isRefreshing, value); }

    public IReadOnlyList<LocationChipItem> SavedLocationChips
    {
        get => _savedLocationChips;
        private set
        {
            _savedLocationChips = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(ShowSavedLocationsBar));
        }
    }
    public bool ShowSavedLocationsBar => _savedLocationChips.Count > 0;

    public bool HasDiffBanner
    {
        get => _hasDiffBanner;
        private set
        {
            if (SetField(ref _hasDiffBanner, value))
            {
                OnPropertyChanged(nameof(HasActiveDiffIndicator));
            }
        }
    }
    public string DiffBannerIcon { get => _diffBannerIcon; private set => SetField(ref _diffBannerIcon, value); }
    public string DiffBannerHeadline { get => _diffBannerHeadline; private set => SetField(ref _diffBannerHeadline, value); }
    public string DiffBannerDetails { get => _diffBannerDetails; private set => SetField(ref _diffBannerDetails, value); }
    public System.Windows.Media.Brush DiffBannerBackground { get => _diffBannerBackground; private set => SetBrush(ref _diffBannerBackground, value); }
    public System.Windows.Media.Brush DiffBannerBorder { get => _diffBannerBorder; private set => SetBrush(ref _diffBannerBorder, value); }
    public System.Windows.Media.Brush DiffBannerTitleForeground { get => _diffBannerTitleForeground; private set => SetBrush(ref _diffBannerTitleForeground, value); }
    public System.Windows.Media.Brush DiffBannerBodyForeground { get => _diffBannerBodyForeground; private set => SetBrush(ref _diffBannerBodyForeground, value); }

    public string TodaySectionTitle { get => _todaySectionTitle; private set => SetField(ref _todaySectionTitle, value); }
    public IReadOnlyList<IntervalDisplayItem> TodayDisplayItems
    {
        get => _todayDisplayItems;
        private set
        {
            _todayDisplayItems = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(HasTodayDisplayItems));
            OnPropertyChanged(nameof(ShowTodayEmptyState));
        }
    }
    public bool HasTodayDisplayItems => _todayDisplayItems.Count > 0;
    public bool ShowTodayEmptyState => _todayDisplayItems.Count == 0;
    public string TodayEmptyMessage { get => _todayEmptyMessage; private set => SetField(ref _todayEmptyMessage, value); }

    public bool ShowOnlyRemainingToday => _settingsService.Current.ShowOnlyRemainingToday;
    public System.Windows.Media.Brush AllDayTabBackground => !ShowOnlyRemainingToday ? ActiveFilterBg : InactiveFilterBg;
    public System.Windows.Media.Brush AllDayTabBorder => !ShowOnlyRemainingToday ? ActiveFilterBorder : InactiveFilterBorder;
    public System.Windows.Media.Brush AllDayTabForeground => !ShowOnlyRemainingToday ? ActiveFilterFg : InactiveFilterFg;
    public System.Windows.Media.Brush RemainingTabBackground => ShowOnlyRemainingToday ? ActiveFilterBg : InactiveFilterBg;
    public System.Windows.Media.Brush RemainingTabBorder => ShowOnlyRemainingToday ? ActiveFilterBorder : InactiveFilterBorder;
    public System.Windows.Media.Brush RemainingTabForeground => ShowOnlyRemainingToday ? ActiveFilterFg : InactiveFilterFg;

    public bool HasTomorrowSchedule
    {
        get => _hasTomorrowSchedule;
        private set
        {
            if (SetField(ref _hasTomorrowSchedule, value))
            {
                OnPropertyChanged(nameof(ShowTomorrowEmptyState));
            }
        }
    }
    public string TomorrowSectionTitle { get => _tomorrowSectionTitle; private set => SetField(ref _tomorrowSectionTitle, value); }
    public string TomorrowPublishedAtText { get => _tomorrowPublishedAtText; private set => SetField(ref _tomorrowPublishedAtText, value); }
    public IReadOnlyList<IntervalDisplayItem> TomorrowDisplayItems
    {
        get => _tomorrowDisplayItems;
        private set
        {
            _tomorrowDisplayItems = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(HasTomorrowDisplayItems));
            OnPropertyChanged(nameof(ShowTomorrowEmptyState));
        }
    }
    public bool HasTomorrowDisplayItems => _tomorrowDisplayItems.Count > 0;
    public bool ShowTomorrowEmptyState => _hasTomorrowSchedule && _tomorrowDisplayItems.Count == 0;
    public string TomorrowEmptyMessage => "Відключень не заплановано";

    public bool IsDragMode
    {
        get => _isDragMode;
        set => SetField(ref _isDragMode, value);
    }

    public WidgetViewModel(ScheduleCoordinator coordinator, SettingsService settingsService)
    {
        _coordinator = coordinator;
        _settingsService = settingsService;
        _isLightTaskbar = Win32Interop.IsSystemTaskbarLightTheme();
        _coordinator.StateChanged += (_, _) => SyncFromCoordinator();
        SyncFromCoordinator();
    }

    public void SetPopupOpen(bool isOpen)
    {
        if (_isPopupOpen == isOpen)
            return;
        _isPopupOpen = isOpen;
        if (isOpen)
        {
            SyncPopupDetails(_coordinator.CurrentSnapshot);
        }
    }

    public void SetFilterMode(bool onlyRemaining)
    {
        _coordinator.SetShowOnlyRemainingToday(onlyRemaining);
        OnPropertyChanged(nameof(ShowOnlyRemainingToday));
        OnPropertyChanged(nameof(AllDayTabBackground));
        OnPropertyChanged(nameof(AllDayTabBorder));
        OnPropertyChanged(nameof(AllDayTabForeground));
        OnPropertyChanged(nameof(RemainingTabBackground));
        OnPropertyChanged(nameof(RemainingTabBorder));
        OnPropertyChanged(nameof(RemainingTabForeground));
        if (_isPopupOpen)
        {
            SyncPopupDetails(_coordinator.CurrentSnapshot);
        }
    }

    public void SelectSavedLocation(string locationId) => _ = _coordinator.ActivateSavedLocationAsync(locationId);

    public void DismissDiffBanner() => _coordinator.DismissActiveDiff();

    public void RefreshAppearance()
    {
        _isLightTaskbar = Win32Interop.IsSystemTaskbarLightTheme();
        SyncFromCoordinator();
    }

    public Task TriggerManualRefreshAsync() => _coordinator.RefreshAsync();

    private void SyncFromCoordinator()
    {
        var snap = _coordinator.CurrentSnapshot;
        IsRefreshing = _coordinator.IsRefreshing;

        PrimaryTextBrush = _isLightTaskbar ? LightThemePrimaryText : DarkThemePrimaryText;
        HoverCardBackground = _isLightTaskbar ? LightThemeHoverBg : DarkThemeHoverBg;
        HoverCardBorder = _isLightTaskbar ? LightThemeHoverBorder : DarkThemeHoverBorder;
        IconCircleBackground = _isLightTaskbar ? LightThemeIconCircleBg : DarkThemeIconCircleBg;
        IconCircleBorder = _isLightTaskbar ? LightThemeIconCircleBorder : DarkThemeIconCircleBorder;
        IconDotStrokeBrush = _isLightTaskbar ? LightThemeDotStroke : DarkThemeDotStroke;

        var normalSubtitle = _isLightTaskbar ? LightThemeSubtitleText : DarkThemeSubtitleText;
        var warningSubtitle = _isLightTaskbar ? LightThemeWarningSubtitleText : DarkThemeWarningSubtitleText;

        IsStatusIconVisible = StatusIconVisibilityFilter.ShouldShowIcon(
            snap.IndicatorState,
            _settingsService.Current.ShowIconOnPowerOn,
            _settingsService.Current.ShowIconOnOutageSoon,
            _settingsService.Current.ShowIconOnPowerOff);

        var region = RegionCatalog.GetById(_coordinator.Provider.ProviderId);
        var activeLoc = _settingsService.GetActiveLocation();

        if (activeLoc is not null)
        {
            CompactBadgeText = activeLoc.TaskbarLabel;
        }
        else if (region.YasnoAddress is not null &&
                 _settingsService.GetSavedCityAddress() is { } savedAddr)
        {
            CompactBadgeText = ShortAddressFormatter.FormatCompactTaskbarLabel(savedAddr.StreetName, savedAddr.HouseName);
        }
        else
        {
            CompactBadgeText = $"{region.ShortBadgePrefix} {snap.SubQueue}";
        }

        Headline = IsRefreshing && snap.TodaySchedule is null ? "Оновлення..." : snap.Headline;
        Subtitle = IsRefreshing && snap.TodaySchedule is null ? "завантаження графіка" : snap.Subtitle;

        switch (snap.IndicatorState)
        {
            case PowerIndicatorState.PowerOn:
                IndicatorBrush = GreenBrush;
                SubtitleBrush = normalSubtitle;
                StatusPillText = "Світло є";
                StatusPillBackground = PowerOnPillBg;
                StatusPillBorder = PowerOnPillBorder;
                StatusPillForeground = PowerOnPillFg;
                break;

            case PowerIndicatorState.OutageSoon:
                IndicatorBrush = YellowBrush;
                SubtitleBrush = warningSubtitle;
                StatusPillText = "Скоро вимкнення";
                StatusPillBackground = OutageSoonPillBg;
                StatusPillBorder = OutageSoonPillBorder;
                StatusPillForeground = OutageSoonPillFg;
                break;

            case PowerIndicatorState.PowerOff:
                IndicatorBrush = RedBrush;
                SubtitleBrush = normalSubtitle;
                StatusPillText = "Немає світла";
                StatusPillBackground = CurrentBadgeBg;
                StatusPillBorder = CurrentCardBorder;
                StatusPillForeground = CurrentBadgeFg;
                break;

            default:
                IndicatorBrush = GrayBrush;
                SubtitleBrush = normalSubtitle;
                StatusPillText = IsRefreshing ? "Оновлення..." : "Немає даних";
                StatusPillBackground = PastBadgeBg;
                StatusPillBorder = PastCardBorder;
                StatusPillForeground = PastTextBrush;
                break;
        }

        SyncDiffBanner(_coordinator.ActiveTodayDiff);

        // Only build popup lists & strings while the hover popup is actually visible!
        if (_isPopupOpen)
        {
            SyncPopupDetails(snap);
        }
    }

    private void SyncPopupDetails(PowerStatusSnapshot snap)
    {
        var region = RegionCatalog.GetById(_coordinator.Provider.ProviderId);
        var activeLoc = _settingsService.GetActiveLocation();
        bool showGroupInProviderTitle = activeLoc is { IsCityAddress: true, AddressDisplayMode: CityAddressDisplayMode.AddressAndGroup } ||
                                        (activeLoc is null && region.YasnoAddress is not null && _settingsService.GetSavedCityAddress() is not null);
        ProviderTitle = showGroupInProviderTitle
            ? $"{_coordinator.Provider.DisplayName} • {region.QueueUnitSingular} {snap.SubQueue}"
            : _coordinator.Provider.DisplayName;

        if (activeLoc is not null)
        {
            QueueHeaderText = activeLoc.PopupHeaderTitle;
            QueueHeaderToolTip = activeLoc.PopupFullToolTip;
        }
        else if (region.YasnoAddress is not null &&
                 _settingsService.GetSavedCityAddress() is { } savedAddr)
        {
            QueueHeaderText = $"{ShortAddressFormatter.FormatFullAddress(savedAddr.StreetName, savedAddr.HouseName, savedAddr.CityName)} ({region.QueueUnitShort} {snap.SubQueue})";
            QueueHeaderToolTip = $"{ShortAddressFormatter.FormatFullAddress(savedAddr.StreetName, savedAddr.HouseName, savedAddr.CityName)}\nГрупа відключень: {snap.SubQueue} ({region.OperatorName})";
        }
        else
        {
            QueueHeaderText = $"{region.QueueUnitSingular} {snap.SubQueue}";
            QueueHeaderToolTip = $"{region.DisplayName}\n{region.QueueUnitSingular} {snap.SubQueue}";
        }

        SavedLocationChips = BuildSavedLocationChips(snap.EvaluatedAt);

        DateOnly todayDate = DateOnly.FromDateTime(snap.EvaluatedAt.DateTime);
        DateOnly tomorrowDate = todayDate.AddDays(1);

        TodaySectionTitle = $"Сьогодні, {FormatUkrainianDate(todayDate)}";
        TomorrowSectionTitle = $"На завтра, {FormatUkrainianDate(tomorrowDate)}";
        LastSourceUpdateText = BuildSourceUpdateText(snap, todayDate);

        var filteredToday = ShowOnlyRemainingToday
            ? snap.TodayIntervals.Where(i => i.ProgressState != IntervalProgressState.Past).ToList()
            : snap.TodayIntervals.ToList();

        TodayDisplayItems = filteredToday.Select(MapIntervalItem).ToList();

        if (snap.TodaySchedule is null)
        {
            TodayEmptyMessage = _coordinator.LastErrorMessage is not null
                ? "Не вдалося завантажити графік"
                : "Графік на сьогодні ще не опубліковано";
        }
        else if (snap.TodayIntervals.Count == 0)
        {
            TodayEmptyMessage = "Відключень на сьогодні не заплановано";
        }
        else
        {
            TodayEmptyMessage = "На залишок доби відключень більше немає";
        }

        HasTomorrowSchedule = snap.TomorrowSchedule is not null;
        if (snap.TomorrowSchedule is not null)
        {
            var localPub = snap.TomorrowSchedule.PublishedAt.ToLocalTime();
            TomorrowPublishedAtText = $"оновлено {localPub:HH:mm}";
            TomorrowDisplayItems = snap.TomorrowIntervals.Select(MapIntervalItem).ToList();
        }
        else
        {
            TomorrowPublishedAtText = string.Empty;
            TomorrowDisplayItems = [];
        }
    }

    private IReadOnlyList<LocationChipItem> BuildSavedLocationChips(DateTimeOffset evaluatedAt)
    {
        var saved = _settingsService.Current.SavedLocations;
        if (saved.Count == 0)
            return [];

        string? activeId = _settingsService.Current.ActiveLocationId;
        var chips = new List<LocationChipItem>(saved.Count);

        foreach (var loc in saved)
        {
            var locSnap = _coordinator.EvaluateLocationSnapshot(loc, evaluatedAt);
            bool isActive = string.Equals(loc.Id, activeId, StringComparison.OrdinalIgnoreCase);

            var dotBrush = locSnap.IndicatorState switch
            {
                PowerIndicatorState.PowerOn => GreenBrush,
                PowerIndicatorState.OutageSoon => YellowBrush,
                PowerIndicatorState.PowerOff => RedBrush,
                _ => GrayBrush
            };

            chips.Add(new LocationChipItem
            {
                LocationId = loc.Id,
                Title = loc.ChipTitle,
                ToolTipText = loc.FormatTooltip(locSnap),
                IsActive = isActive,
                StatusDotBrush = dotBrush,
                ChipBackground = isActive ? ActiveFilterBg : InactiveChipBg,
                ChipBorder = isActive ? ActiveFilterBorder : InactiveChipBorder,
                ChipForeground = isActive ? ActiveFilterFg : InactiveChipFg
            });
        }

        return chips;
    }

    private void SyncDiffBanner(ScheduleDiffResult? diff)
    {
        if (diff is null || !diff.HasChanges)
        {
            HasDiffBanner = false;
            DiffBannerHeadline = string.Empty;
            DiffBannerDetails = string.Empty;
            return;
        }

        HasDiffBanner = true;
        DiffBannerHeadline = diff.FormatHeadline();
        DiffBannerDetails = diff.FormatDetails();

        switch (diff.Severity)
        {
            case ScheduleChangeSeverity.Improved:
                DiffBannerIcon = "▲";
                DiffBannerBackground = ImprovedBannerBg;
                DiffBannerBorder = ImprovedBannerBorder;
                DiffBannerTitleForeground = ImprovedBannerTitle;
                DiffBannerBodyForeground = ImprovedBannerBody;
                break;

            case ScheduleChangeSeverity.Worsened:
                DiffBannerIcon = "▼";
                DiffBannerBackground = WorsenedBannerBg;
                DiffBannerBorder = WorsenedBannerBorder;
                DiffBannerTitleForeground = WorsenedBannerTitle;
                DiffBannerBodyForeground = WorsenedBannerBody;
                break;

            default:
                DiffBannerIcon = "⇄";
                DiffBannerBackground = ShiftedBannerBg;
                DiffBannerBorder = ShiftedBannerBorder;
                DiffBannerTitleForeground = ShiftedBannerTitle;
                DiffBannerBodyForeground = ShiftedBannerBody;
                break;
        }
    }

    private string BuildSourceUpdateText(PowerStatusSnapshot snap, DateOnly todayDate)
    {
        var referenceSchedule = snap.TodaySchedule ?? snap.TomorrowSchedule;
        if (referenceSchedule is null)
        {
            if (IsRefreshing)
                return $"Завантаження з {_coordinator.Provider.SourceDescription}...";
            if (_coordinator.LastErrorMessage is not null)
                return "Помилка мережевого з'єднання";
            return "Очікування публікації графіка";
        }

        DateTimeOffset publishedLocal = referenceSchedule.PublishedAt.ToLocalTime();
        DateOnly publishedDay = DateOnly.FromDateTime(publishedLocal.DateTime);

        string dayLabel = publishedDay == todayDate
            ? $"сьогодні о {publishedLocal:HH:mm}"
            : publishedDay == todayDate.AddDays(-1)
                ? $"вчора о {publishedLocal:HH:mm}"
                : $"{publishedLocal:dd.MM} о {publishedLocal:HH:mm}";

        string suffix = _coordinator.LastErrorMessage is not null ? " • офлайн-кеш" : string.Empty;
        return $"Оновлено: {dayLabel}{suffix}";
    }

    private static IntervalDisplayItem MapIntervalItem(ScheduleIntervalView view)
    {
        string durationText = FormatIntervalLength(view.Interval.Duration);

        return view.ProgressState switch
        {
            IntervalProgressState.Past => new IntervalDisplayItem
            {
                TimeRange = view.Interval.ToString(),
                DurationText = durationText,
                BadgeText = "Минуло",
                RowOpacity = 0.46,
                CardBackground = PastCardBg,
                CardBorder = PastCardBorder,
                TimeForeground = PastTextBrush,
                BadgeBackground = PastBadgeBg,
                BadgeForeground = PastTextBrush,
                DotBrush = GrayBrush
            },
            IntervalProgressState.Current => new IntervalDisplayItem
            {
                TimeRange = view.Interval.ToString(),
                DurationText = durationText,
                BadgeText = "Зараз",
                RowOpacity = 1.0,
                CardBackground = CurrentCardBg,
                CardBorder = CurrentCardBorder,
                TimeForeground = CurrentTextBrush,
                BadgeBackground = CurrentBadgeBg,
                BadgeForeground = CurrentBadgeFg,
                DotBrush = RedBrush
            },
            _ => new IntervalDisplayItem
            {
                TimeRange = view.Interval.ToString(),
                DurationText = durationText,
                BadgeText = durationText,
                RowOpacity = 1.0,
                CardBackground = FutureCardBg,
                CardBorder = FutureCardBorder,
                TimeForeground = FutureTextBrush,
                BadgeBackground = FutureBadgeBg,
                BadgeForeground = FutureBadgeFg,
                DotBrush = FutureDotBrush
            }
        };
    }

    private static string FormatIntervalLength(TimeSpan duration)
    {
        int hours = (int)duration.TotalHours;
        int minutes = duration.Minutes;
        if (hours > 0 && minutes > 0)
            return $"{hours}г {minutes}хв";
        if (hours > 0)
            return $"{hours} год";
        return $"{minutes} хв";
    }

    private static string FormatUkrainianDate(DateOnly date) =>
        string.Create(CultureInfo.InvariantCulture, $"{date.Day} {UkrainianMonthsGenitive[date.Month]}");

    private static SolidColorBrush FreezeBrush(byte r, byte g, byte b) =>
        FreezeBrush(0xFF, r, g, b);

    private static SolidColorBrush FreezeBrush(byte a, byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(a, r, g, b));
        brush.Freeze();
        return brush;
    }

    private bool SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
            return false;
        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    private void SetBrush(ref System.Windows.Media.Brush field, System.Windows.Media.Brush value, [CallerMemberName] string? propertyName = null)
    {
        if (ReferenceEquals(field, value))
            return;
        field = value;
        OnPropertyChanged(propertyName);
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
