using System.IO;
using System.Windows.Threading;
using KyivElectroWidget.Core.Models;
using KyivElectroWidget.Core.Providers;
using KyivElectroWidget.Core.Regions;
using KyivElectroWidget.Core.Services;

namespace KyivElectroWidget.App.Services;

public sealed class ScheduleCoordinator : IDisposable
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan EvaluationTickInterval = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan AddressQueueReverifyInterval = TimeSpan.FromHours(12);

    private readonly SettingsService _settingsService;
    private readonly TodayScheduleCacheStore _defaultCacheStore;
    private readonly string _cacheDirectory;
    private readonly Func<string, IScheduleProvider> _providerFactory;
    private readonly KyivAddressLookupClient _addressLookupClient = new();
    private readonly DispatcherTimer _pollTimer;
    private readonly DispatcherTimer _evaluationTimer;
    private readonly SemaphoreSlim _refreshLock = new(1, 1);

    private readonly Dictionary<string, IScheduleProvider> _providers = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, TodayScheduleCacheStore> _cacheStores = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, IReadOnlyDictionary<DateOnly, DailySchedule>> _schedulesByProvider = new(StringComparer.OrdinalIgnoreCase);

    private IScheduleProvider _provider;
    private DateTime _lastAddressQueueVerifyUtc = DateTime.MinValue;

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
        _defaultCacheStore = todayCacheStore;
        _cacheDirectory = Path.GetDirectoryName(todayCacheStore.CacheFilePath) ?? string.Empty;

        _providers[initialProvider.ProviderId] = initialProvider;
        _cacheStores["kyiv"] = todayCacheStore;

        PreloadDiskCaches();

        CurrentSnapshot = ScheduleEvaluator.Evaluate(
            DateTimeOffset.Now,
            _settingsService.Current.SubQueue,
            GetSchedulesForProvider(_provider.ProviderId));

        _pollTimer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = PollInterval
        };
        _pollTimer.Tick += async (_, _) => await RefreshAsync();

        _evaluationTimer = new DispatcherTimer(DispatcherPriority.Normal)
        {
            Interval = EvaluationTickInterval
        };
        _evaluationTimer.Tick += (_, _) => ReevaluateNow(forceNotify: false);
    }

    public void Start()
    {
        _pollTimer.Start();
        _evaluationTimer.Start();
        _ = RefreshAsync();
    }

    public PowerStatusSnapshot EvaluateLocationSnapshot(SavedLocationProfile location, DateTimeOffset nowLocal)
    {
        var schedules = GetSchedulesForProvider(location.ProviderId);
        return ScheduleEvaluator.Evaluate(nowLocal, location.SubQueue, schedules);
    }

    public void SetPrimaryStandardQueue(string providerId, string subQueue)
    {
        string normProvider = RegionCatalog.NormalizeProviderId(providerId);
        if (!RegionCatalog.IsValidQueueForRegion(normProvider, subQueue))
            return;

        string normalized = SubQueueId.Normalize(subQueue);
        _settingsService.SetPrimaryStandardQueue(normProvider, normalized);
        _provider = GetOrCreateProvider(normProvider);
        ActiveTodayDiff = null;
        ReevaluateNow();

        if (!_schedulesByProvider.TryGetValue(normProvider, out var existing) || existing.Count == 0)
        {
            _ = RefreshAsync();
        }
    }

    public void SetSubQueue(string subQueue) => SetPrimaryStandardQueue("kyiv", subQueue);

    public async Task ActivateSavedLocationAsync(string locationId)
    {
        if (!_settingsService.ActivateLocation(locationId))
            return;

        string targetProviderId = _settingsService.Current.ProviderMode;
        _provider = GetOrCreateProvider(targetProviderId);
        ActiveTodayDiff = null;
        ReevaluateNow();

        if (!_schedulesByProvider.TryGetValue(targetProviderId, out var existing) || existing.Count == 0)
        {
            await RefreshAsync();
        }
    }

    public async Task ReloadAfterLocationsModifiedAsync()
    {
        string targetProviderId = _settingsService.Current.ProviderMode;
        _provider = GetOrCreateProvider(targetProviderId);
        _lastAddressQueueVerifyUtc = DateTime.MinValue;
        ActiveTodayDiff = null;
        ReevaluateNow();
        await RefreshAsync();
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

            // Re-verify DTEK/YASNO building -> queue mapping at most once every 12 hours
            var nowUtc = DateTime.UtcNow;
            if ((nowUtc - _lastAddressQueueVerifyUtc) >= AddressQueueReverifyInterval)
            {
                await RefreshSavedCityAddressQueuesAsync();
                _lastAddressQueueVerifyUtc = nowUtc;
            }

            var requiredProviderIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                _provider.ProviderId
            };
            foreach (var loc in _settingsService.Current.SavedLocations)
            {
                if (!string.IsNullOrWhiteSpace(loc.ProviderId))
                {
                    requiredProviderIds.Add(RegionCatalog.NormalizeProviderId(loc.ProviderId));
                }
            }

            PruneUnusedProviders(requiredProviderIds);

            DateOnly todayDate = DateOnly.FromDateTime(DateTime.Now);
            if (ActiveTodayDiff is not null && ActiveTodayDiff.TargetDate != todayDate)
            {
                ActiveTodayDiff = null;
            }

            Exception? activeProviderError = null;
            using var concurrencyGate = new SemaphoreSlim(4, 4);

            var fetchTasks = requiredProviderIds.Select(async pid =>
            {
                await concurrencyGate.WaitAsync();
                try
                {
                    var prov = GetOrCreateProvider(pid);
                    var fetched = await prov.FetchSchedulesAsync();
                    return (ProviderId: pid, Schedules: (IReadOnlyDictionary<DateOnly, DailySchedule>?)fetched, Error: (Exception?)null);
                }
                catch (Exception ex)
                {
                    return (ProviderId: pid, Schedules: null, Error: ex);
                }
                finally
                {
                    concurrencyGate.Release();
                }
            }).ToArray();

            var fetchResults = await Task.WhenAll(fetchTasks);

            foreach (var (pid, fetched, err) in fetchResults)
            {
                if (fetched is not null)
                {
                    _schedulesByProvider[pid] = fetched;

                    var cacheStore = GetCacheStoreForProvider(pid);
                    if (fetched.TryGetValue(todayDate, out var fetchedToday))
                    {
                        if (string.Equals(pid, _provider.ProviderId, StringComparison.OrdinalIgnoreCase))
                        {
                            var previousToday = cacheStore.TryLoad(todayDate, pid);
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
                        }

                        cacheStore.Save(fetchedToday, pid);
                    }
                }
                else if (err is not null && string.Equals(pid, _provider.ProviderId, StringComparison.OrdinalIgnoreCase))
                {
                    activeProviderError = err;
                }
            }

            if (activeProviderError is not null)
            {
                LastErrorMessage = activeProviderError.Message;
            }
            else
            {
                LastSuccessfulPollAt = DateTimeOffset.Now;
                LastErrorMessage = null;
            }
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

    private async Task RefreshSavedCityAddressQueuesAsync()
    {
        var addressLocations = _settingsService.Current.SavedLocations
            .Where(l => l.IsCityAddress && l.StreetId is > 0 && l.HouseId is > 0)
            .ToList();

        foreach (var loc in addressLocations)
        {
            var region = RegionCatalog.GetById(loc.ProviderId);
            if (region.YasnoAddress is not { } yasno)
                continue;
            if (yasno.HasCities && loc.CityId is not > 0)
                continue;

            try
            {
                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                var fresh = await _addressLookupClient.ResolveGroupAsync(
                    yasno.RegionId,
                    yasno.DsoId,
                    loc.CityId,
                    loc.StreetId!.Value,
                    loc.HouseId!.Value,
                    cts.Token);
                if (fresh is not null &&
                    SubQueueId.IsValid(fresh.QueueCode) &&
                    !string.Equals(fresh.QueueCode, loc.SubQueue, StringComparison.Ordinal))
                {
                    bool isActive = string.Equals(_settingsService.Current.ActiveLocationId, loc.Id, StringComparison.OrdinalIgnoreCase);
                    _settingsService.AddOrUpdateLocation(loc with { SubQueue = fresh.QueueCode }, setActive: isActive);
                }
            }
            catch
            {
                // Non-fatal: continue with last known queue
            }
        }
    }

    public void ReevaluateNow(bool forceNotify = true)
    {
        DateOnly todayDate = DateOnly.FromDateTime(DateTime.Now);
        bool diffCleared = false;
        if (ActiveTodayDiff is not null && ActiveTodayDiff.TargetDate != todayDate)
        {
            ActiveTodayDiff = null;
            diffCleared = true;
        }

        var previous = CurrentSnapshot;
        var next = ScheduleEvaluator.Evaluate(
            DateTimeOffset.Now,
            _settingsService.Current.SubQueue,
            GetSchedulesForProvider(_provider.ProviderId));

        CurrentSnapshot = next;

        if (forceNotify ||
            diffCleared ||
            previous.IndicatorState != next.IndicatorState ||
            !string.Equals(previous.Headline, next.Headline, StringComparison.Ordinal) ||
            !string.Equals(previous.Subtitle, next.Subtitle, StringComparison.Ordinal) ||
            !string.Equals(previous.SubQueue, next.SubQueue, StringComparison.Ordinal) ||
            previous.TodayIntervals.Count != next.TodayIntervals.Count ||
            previous.TomorrowIntervals.Count != next.TomorrowIntervals.Count)
        {
            StateChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private void PreloadDiskCaches()
    {
        DateOnly today = DateOnly.FromDateTime(DateTime.Now);
        var providerIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            _provider.ProviderId
        };
        foreach (var loc in _settingsService.Current.SavedLocations)
        {
            if (!string.IsNullOrWhiteSpace(loc.ProviderId))
                providerIds.Add(loc.ProviderId);
        }

        foreach (string pid in providerIds)
        {
            var cached = GetCacheStoreForProvider(pid).TryLoad(today, pid);
            if (cached is not null)
            {
                _schedulesByProvider[pid] = new Dictionary<DateOnly, DailySchedule> { [today] = cached };
            }
        }
    }

    private IReadOnlyDictionary<DateOnly, DailySchedule> GetSchedulesForProvider(string providerId) =>
        _schedulesByProvider.TryGetValue(providerId, out var dict)
            ? dict
            : new Dictionary<DateOnly, DailySchedule>();

    private void PruneUnusedProviders(HashSet<string> activeProviderIds)
    {
        var staleScheduleKeys = _schedulesByProvider.Keys
            .Where(k => !activeProviderIds.Contains(k))
            .ToList();
        foreach (string key in staleScheduleKeys)
        {
            _schedulesByProvider.Remove(key);
        }

        var staleProviderKeys = _providers.Keys
            .Where(k => !activeProviderIds.Contains(k))
            .ToList();
        foreach (string key in staleProviderKeys)
        {
            if (_providers.Remove(key, out var removed) && !ReferenceEquals(removed, _provider))
            {
                removed.Dispose();
            }
        }
    }

    private IScheduleProvider GetOrCreateProvider(string providerId)
    {
        string key = string.IsNullOrWhiteSpace(providerId) ? "kyiv" : providerId.Trim().ToLowerInvariant();
        if (!_providers.TryGetValue(key, out var provider))
        {
            provider = _providerFactory(key);
            _providers[key] = provider;
        }
        return provider;
    }

    private TodayScheduleCacheStore GetCacheStoreForProvider(string providerId)
    {
        string key = string.IsNullOrWhiteSpace(providerId) ? "kyiv" : providerId.Trim().ToLowerInvariant();
        if (!_cacheStores.TryGetValue(key, out var store))
        {
            store = string.Equals(key, "kyiv", StringComparison.OrdinalIgnoreCase)
                ? _defaultCacheStore
                : new TodayScheduleCacheStore(Path.Combine(_cacheDirectory, $"today-cache-{key}.json"));
            _cacheStores[key] = store;
        }
        return store;
    }

    public void Dispose()
    {
        _pollTimer.Stop();
        _evaluationTimer.Stop();
        _refreshLock.Dispose();
        _addressLookupClient.Dispose();

        foreach (var prov in _providers.Values)
        {
            prov.Dispose();
        }
        _providers.Clear();
    }
}
