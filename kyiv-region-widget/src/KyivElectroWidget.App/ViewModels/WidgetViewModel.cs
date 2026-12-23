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

    // Diff Banner Palettes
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

    public event PropertyChangedEventHandler? PropertyChanged;

    public string ProviderTitle { get; private set; } = string.Empty;
    public string CompactBadgeText { get; private set; } = "Крем 5.1";
    public bool HasActiveDiffIndicator => HasDiffBanner;

    public string Headline { get; private set; } = "Завантаження...";
    public string Subtitle { get; private set; } = "очікування даних";
    public System.Windows.Media.Brush IndicatorBrush { get; private set; } = GrayBrush;
    public System.Windows.Media.Brush PrimaryTextBrush { get; private set; } = DarkThemePrimaryText;
    public System.Windows.Media.Brush SubtitleBrush { get; private set; } = DarkThemeSubtitleText;
    public System.Windows.Media.Brush HoverCardBackground { get; private set; } = DarkThemeHoverBg;
    public System.Windows.Media.Brush HoverCardBorder { get; private set; } = DarkThemeHoverBorder;
    public System.Windows.Media.Brush IconCircleBackground { get; private set; } = DarkThemeIconCircleBg;
    public System.Windows.Media.Brush IconCircleBorder { get; private set; } = DarkThemeIconCircleBorder;
    public System.Windows.Media.Brush IconDotStrokeBrush { get; private set; } = DarkThemeDotStroke;
    public bool IsStatusIconVisible { get; private set; } = true;

    public string QueueHeaderText { get; private set; } = "Черга 5.1";
    public string QueueHeaderToolTip { get; private set; } = string.Empty;
    public string StatusPillText { get; private set; } = "Завантаження";
    public System.Windows.Media.Brush StatusPillBackground { get; private set; } = PastBadgeBg;
    public System.Windows.Media.Brush StatusPillBorder { get; private set; } = PastCardBorder;
    public System.Windows.Media.Brush StatusPillForeground { get; private set; } = PastTextBrush;

    public string LastSourceUpdateText { get; private set; } = "Оновлення графіка...";
    public bool IsRefreshing { get; private set; }

    public IReadOnlyList<LocationChipItem> SavedLocationChips { get; private set; } = [];
    public bool ShowSavedLocationsBar => SavedLocationChips.Count > 0;

    // Schedule Change Banner properties
    public bool HasDiffBanner { get; private set; }
    public string DiffBannerIcon { get; private set; } = "●";
    public string DiffBannerHeadline { get; private set; } = string.Empty;
    public string DiffBannerDetails { get; private set; } = string.Empty;
    public System.Windows.Media.Brush DiffBannerBackground { get; private set; } = ImprovedBannerBg;
    public System.Windows.Media.Brush DiffBannerBorder { get; private set; } = ImprovedBannerBorder;
    public System.Windows.Media.Brush DiffBannerTitleForeground { get; private set; } = ImprovedBannerTitle;
    public System.Windows.Media.Brush DiffBannerBodyForeground { get; private set; } = ImprovedBannerBody;

    public string TodaySectionTitle { get; private set; } = "Сьогодні";
    public IReadOnlyList<IntervalDisplayItem> TodayDisplayItems { get; private set; } = [];
    public bool HasTodayDisplayItems => TodayDisplayItems.Count > 0;
    public bool ShowTodayEmptyState => TodayDisplayItems.Count == 0;
    public string TodayEmptyMessage { get; private set; } = "Завантаження графіка...";

    public bool ShowOnlyRemainingToday => _settingsService.Current.ShowOnlyRemainingToday;
    public System.Windows.Media.Brush AllDayTabBackground => !ShowOnlyRemainingToday ? ActiveFilterBg : InactiveFilterBg;
    public System.Windows.Media.Brush AllDayTabBorder => !ShowOnlyRemainingToday ? ActiveFilterBorder : InactiveFilterBorder;
    public System.Windows.Media.Brush AllDayTabForeground => !ShowOnlyRemainingToday ? ActiveFilterFg : InactiveFilterFg;
    public System.Windows.Media.Brush RemainingTabBackground => ShowOnlyRemainingToday ? ActiveFilterBg : InactiveFilterBg;
    public System.Windows.Media.Brush RemainingTabBorder => ShowOnlyRemainingToday ? ActiveFilterBorder : InactiveFilterBorder;
    public System.Windows.Media.Brush RemainingTabForeground => ShowOnlyRemainingToday ? ActiveFilterFg : InactiveFilterFg;

    public bool HasTomorrowSchedule { get; private set; }
    public string TomorrowSectionTitle { get; private set; } = "На завтра";
    public string TomorrowPublishedAtText { get; private set; } = string.Empty;
    public IReadOnlyList<IntervalDisplayItem> TomorrowDisplayItems { get; private set; } = [];
    public bool HasTomorrowDisplayItems => TomorrowDisplayItems.Count > 0;
    public bool ShowTomorrowEmptyState => HasTomorrowSchedule && TomorrowDisplayItems.Count == 0;
    public string TomorrowEmptyMessage { get; private set; } = "Відключень не заплановано";

    public bool IsDragMode
    {
        get => _isDragMode;
        set
        {
            if (_isDragMode != value)
            {
                _isDragMode = value;
                OnPropertyChanged();
            }
        }
    }

    public WidgetViewModel(ScheduleCoordinator coordinator, SettingsService settingsService)
    {
        _coordinator = coordinator;
        _settingsService = settingsService;
        _coordinator.StateChanged += (_, _) => SyncFromCoordinator();
        SyncFromCoordinator();
    }

    public void SetFilterMode(bool onlyRemaining) => _coordinator.SetShowOnlyRemainingToday(onlyRemaining);

    public void SelectSavedLocation(string locationId) => _ = _coordinator.ActivateSavedLocationAsync(locationId);

    public void DismissDiffBanner() => _coordinator.DismissActiveDiff();

    public void RefreshAppearance() => SyncFromCoordinator();

    public Task TriggerManualRefreshAsync() => _coordinator.RefreshAsync();

    private void SyncFromCoordinator()
    {
        var snap = _coordinator.CurrentSnapshot;
        IsRefreshing = _coordinator.IsRefreshing;

        bool isLightTaskbar = Win32Interop.IsSystemTaskbarLightTheme();
        PrimaryTextBrush = isLightTaskbar ? LightThemePrimaryText : DarkThemePrimaryText;
        HoverCardBackground = isLightTaskbar ? LightThemeHoverBg : DarkThemeHoverBg;
        HoverCardBorder = isLightTaskbar ? LightThemeHoverBorder : DarkThemeHoverBorder;
        IconCircleBackground = isLightTaskbar ? LightThemeIconCircleBg : DarkThemeIconCircleBg;
        IconCircleBorder = isLightTaskbar ? LightThemeIconCircleBorder : DarkThemeIconCircleBorder;
        IconDotStrokeBrush = isLightTaskbar ? LightThemeDotStroke : DarkThemeDotStroke;

        var normalSubtitle = isLightTaskbar ? LightThemeSubtitleText : DarkThemeSubtitleText;
        var warningSubtitle = isLightTaskbar ? LightThemeWarningSubtitleText : DarkThemeWarningSubtitleText;

        IsStatusIconVisible = StatusIconVisibilityFilter.ShouldShowIcon(
            snap.IndicatorState,
            _settingsService.Current.ShowIconOnPowerOn,
            _settingsService.Current.ShowIconOnOutageSoon,
            _settingsService.Current.ShowIconOnPowerOff);

        var region = RegionCatalog.GetById(_coordinator.Provider.ProviderId);
        var activeLoc = _settingsService.GetActiveLocation();
        bool showGroupInProviderTitle = activeLoc is { IsCityAddress: true, AddressDisplayMode: CityAddressDisplayMode.AddressAndGroup } ||
                                        (activeLoc is null && region.YasnoAddress is not null && _settingsService.GetSavedCityAddress() is not null);
        ProviderTitle = showGroupInProviderTitle
            ? $"{_coordinator.Provider.DisplayName} • {region.QueueUnitSingular} {snap.SubQueue}"
            : _coordinator.Provider.DisplayName;

        if (activeLoc is not null)
        {
            CompactBadgeText = activeLoc.TaskbarLabel;
            QueueHeaderText = activeLoc.PopupHeaderTitle;
            QueueHeaderToolTip = activeLoc.PopupFullToolTip;
        }
        else if (region.YasnoAddress is not null &&
                 _settingsService.GetSavedCityAddress() is { } savedAddr)
        {
            CompactBadgeText = ShortAddressFormatter.FormatCompactTaskbarLabel(savedAddr.StreetName, savedAddr.HouseName);
            QueueHeaderText = $"{ShortAddressFormatter.FormatFullAddress(savedAddr.StreetName, savedAddr.HouseName, savedAddr.CityName)} ({region.QueueUnitShort} {snap.SubQueue})";
            QueueHeaderToolTip = $"{ShortAddressFormatter.FormatFullAddress(savedAddr.StreetName, savedAddr.HouseName, savedAddr.CityName)}\nГрупа відключень: {snap.SubQueue} ({region.OperatorName})";
        }
        else
        {
            CompactBadgeText = $"{region.ShortBadgePrefix} {snap.SubQueue}";
            QueueHeaderText = $"{region.QueueUnitSingular} {snap.SubQueue}";
            QueueHeaderToolTip = $"{region.DisplayName}\n{region.QueueUnitSingular} {snap.SubQueue}";
        }

        SavedLocationChips = BuildSavedLocationChips(snap.EvaluatedAt);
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

        NotifyAllChanged();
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

    private void NotifyAllChanged() =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
