using System.Windows.Threading;
using KyivElectroWidget.Core.Models;
using KyivElectroWidget.Core.Providers;
using KyivElectroWidget.Core.Services;

namespace KyivElectroWidget.App.Services;

public sealed class ScheduleCoordinator : IDisposable
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan EvaluationTickInterval = TimeSpan.FromSeconds(15);

    private readonly SettingsService _settingsService;
    private readonly TodayScheduleCacheStore _todayCacheStore;
    private readonly Func<string, IScheduleProvider> _providerFactory;
    private readonly KyivAddressLookupClient _addressLookupClient = new();
    private readonly DispatcherTimer _pollTimer;
    private readonly DispatcherTimer _evaluationTimer;
    private readonly SemaphoreSlim _refreshLock = new(1, 1);

    private IScheduleProvider _provider;
    private IReadOnlyDictionary<DateOnly, DailySchedule> _latestSchedules =
        new Dictionary<DateOnly, DailySchedule>();

    public IScheduleProvider Provider => _provider;
    public PowerStatusSnapshot CurrentSnapshot { get; private set; }
    public ScheduleDiffResult? ActiveTodayDiff { get; private set; }
    public DateTimeOffset? LastSuccessfulPollAt { get; private set; }
    public string? LastErrorMessage { get; private set; }
    public bool IsRefreshing { get; private set; }

    public event EventHandler? StateChanged;
    public event EventHandler<ScheduleDiffResult>? ScheduleDiffDetected;

    public ScheduleCoordinator(
        IScheduleProvider initialProvider,
        Func<string, IScheduleProvider> providerFactory,
        SettingsService settingsService,
        TodayScheduleCacheStore todayCacheStore)
    {
        _provider = initialProvider;
        _providerFactory = providerFactory;
        _settingsService = settingsService;
        _todayCacheStore = todayCacheStore;

        DateOnly today = DateOnly.FromDateTime(DateTime.Now);
        var cachedToday = _todayCacheStore.TryLoad(today, _provider.ProviderId);
        if (cachedToday is not null)
        {
            _latestSchedules = new Dictionary<DateOnly, DailySchedule> { [today] = cachedToday };
        }

        CurrentSnapshot = ScheduleEvaluator.Evaluate(
            DateTimeOffset.Now,
            _settingsService.Current.SubQueue,
            _latestSchedules);

        _pollTimer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = PollInterval
        };
        _pollTimer.Tick += async (_, _) => await RefreshAsync();

        _evaluationTimer = new DispatcherTimer(DispatcherPriority.Normal)
        {
            Interval = EvaluationTickInterval
        };
        _evaluationTimer.Tick += (_, _) => ReevaluateNow();
    }

    public void Start()
    {
        _pollTimer.Start();
        _evaluationTimer.Start();
        _ = RefreshAsync();
    }

    public void SetSubQueue(string subQueue)
    {
        if (!SubQueueId.IsValid(subQueue))
            return;

        string normalized = SubQueueId.Normalize(subQueue);
        bool switchingBackToRegion = _provider.ProviderId == "kyiv-city";

        if (!switchingBackToRegion &&
            string.Equals(_settingsService.Current.SubQueue, normalized, StringComparison.Ordinal))
        {
            return;
        }

        if (switchingBackToRegion)
        {
            _ = SwitchToKyivRegionGroupAsync(normalized);
            return;
        }

        _settingsService.Current.SubQueue = normalized;
        _settingsService.Save();
        ActiveTodayDiff = null;
        ReevaluateNow();
    }

    public async Task SwitchToKyivRegionGroupAsync(string subQueue)
    {
        if (!SubQueueId.IsValidStandard(subQueue))
            return;

        await _refreshLock.WaitAsync();
        try
        {
            _settingsService.SetKyivRegionGroup(subQueue);
            SwapProviderUnsafe("kyiv");
        }
        finally
        {
            _refreshLock.Release();
        }

        ReevaluateNow();
        await RefreshAsync();
    }

    public async Task SwitchToKyivCityAddressAsync(SavedKyivAddress address)
    {
        if (!SubQueueId.IsValid(address.ResolvedQueue))
            return;

        await _refreshLock.WaitAsync();
        try
        {
            _settingsService.SetKyivCityAddress(address);
            SwapProviderUnsafe("kyiv-city");
        }
        finally
        {
            _refreshLock.Release();
        }

        ReevaluateNow();
        await RefreshAsync();
    }

    private void SwapProviderUnsafe(string targetProviderId)
    {
        if (!string.Equals(_provider.ProviderId, targetProviderId, StringComparison.OrdinalIgnoreCase))
        {
            var oldProvider = _provider;
            _provider = _providerFactory(targetProviderId);
            oldProvider.Dispose();
        }

        ActiveTodayDiff = null;
        LastErrorMessage = null;
        _latestSchedules = new Dictionary<DateOnly, DailySchedule>();

        DateOnly today = DateOnly.FromDateTime(DateTime.Now);
        var cachedToday = _todayCacheStore.TryLoad(today, _provider.ProviderId);
        if (cachedToday is not null)
        {
            _latestSchedules = new Dictionary<DateOnly, DailySchedule> { [today] = cachedToday };
        }
    }

    public void SetShowOnlyRemainingToday(bool onlyRemaining)
    {
        _settingsService.Current.ShowOnlyRemainingToday = onlyRemaining;
        _settingsService.Save();
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void SetEnableToastNotifications(bool enabled)
    {
        _settingsService.Current.EnableToastNotifications = enabled;
        _settingsService.Save();
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void DismissActiveDiff()
    {
        if (ActiveTodayDiff is not null)
        {
            ActiveTodayDiff = null;
            StateChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public async Task RefreshAsync()
    {
        if (!await _refreshLock.WaitAsync(0))
            return;

        ScheduleDiffResult? newlyDetectedDiff = null;

        try
        {
            IsRefreshing = true;
            StateChanged?.Invoke(this, EventArgs.Empty);

            // Keep Kyiv City address->queue mapping up to date if DTEK KEM reassigns a building
            if (string.Equals(_provider.ProviderId, "kyiv-city", StringComparison.OrdinalIgnoreCase))
            {
                var savedAddr = _settingsService.GetSavedCityAddress();
                if (savedAddr is not null)
                {
                    try
                    {
                        using var groupCts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                        var freshGroup = await _addressLookupClient.ResolveGroupAsync(
                            savedAddr.StreetId,
                            savedAddr.HouseId,
                            groupCts.Token);

                        if (freshGroup is not null &&
                            SubQueueId.IsValid(freshGroup.QueueCode) &&
                            !string.Equals(freshGroup.QueueCode, savedAddr.ResolvedQueue, StringComparison.Ordinal))
                        {
                            _settingsService.SetKyivCityAddress(savedAddr with { ResolvedQueue = freshGroup.QueueCode });
                        }
                    }
                    catch
                    {
                        // Non-fatal: continue with last resolved queue
                    }
                }
            }

            var fetched = await _provider.FetchSchedulesAsync();

            DateOnly todayDate = DateOnly.FromDateTime(DateTime.Now);
            if (ActiveTodayDiff is not null && ActiveTodayDiff.TargetDate != todayDate)
            {
                ActiveTodayDiff = null;
            }

            if (fetched.TryGetValue(todayDate, out var fetchedToday))
            {
                var previousToday = _todayCacheStore.TryLoad(todayDate, _provider.ProviderId);
                if (previousToday is not null)
                {
                    string activeQueue = _settingsService.Current.SubQueue;
                    var diff = ScheduleDiffCalculator.Calculate(
                        todayDate,
                        activeQueue,
                        previousToday.GetIntervalsForQueue(activeQueue),
                        fetchedToday.GetIntervalsForQueue(activeQueue),
                        DateTimeOffset.Now);

                    if (diff.HasChanges)
                    {
                        ActiveTodayDiff = diff;
                        newlyDetectedDiff = diff;
                    }
                }

                _todayCacheStore.Save(fetchedToday, _provider.ProviderId);
            }

            _latestSchedules = fetched;
            LastSuccessfulPollAt = DateTimeOffset.Now;
            LastErrorMessage = null;
        }
        catch (Exception ex)
        {
            LastErrorMessage = ex.Message;
        }
        finally
        {
            IsRefreshing = false;
            _refreshLock.Release();
            ReevaluateNow();

            if (newlyDetectedDiff is not null && _settingsService.Current.EnableToastNotifications)
            {
                ScheduleDiffDetected?.Invoke(this, newlyDetectedDiff);
            }
        }
    }

    public void ReevaluateNow()
    {
        DateOnly todayDate = DateOnly.FromDateTime(DateTime.Now);
        if (ActiveTodayDiff is not null && ActiveTodayDiff.TargetDate != todayDate)
        {
            ActiveTodayDiff = null;
        }

        CurrentSnapshot = ScheduleEvaluator.Evaluate(
            DateTimeOffset.Now,
            _settingsService.Current.SubQueue,
            _latestSchedules);

        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Dispose()
    {
        _pollTimer.Stop();
        _evaluationTimer.Stop();
        _refreshLock.Dispose();
        _addressLookupClient.Dispose();
        _provider.Dispose();
    }
}
