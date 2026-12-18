using System.Windows.Threading;
using KyivElectroWidget.Core.Models;
using KyivElectroWidget.Core.Providers;
using KyivElectroWidget.Core.Services;

namespace KyivElectroWidget.App.Services;

public sealed class ScheduleCoordinator : IDisposable
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan EvaluationTickInterval = TimeSpan.FromSeconds(15);

    private readonly IScheduleProvider _provider;
    private readonly SettingsService _settingsService;
    private readonly TodayScheduleCacheStore _todayCacheStore;
    private readonly DispatcherTimer _pollTimer;
    private readonly DispatcherTimer _evaluationTimer;
    private readonly SemaphoreSlim _refreshLock = new(1, 1);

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
        IScheduleProvider provider,
        SettingsService settingsService,
        TodayScheduleCacheStore todayCacheStore)
    {
        _provider = provider;
        _settingsService = settingsService;
        _todayCacheStore = todayCacheStore;

        // Pre-populate from today's local disk cache if available so the widget renders immediately offline
        DateOnly today = DateOnly.FromDateTime(DateTime.Now);
        var cachedToday = _todayCacheStore.TryLoad(today);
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
        if (string.Equals(_settingsService.Current.SubQueue, normalized, StringComparison.Ordinal))
            return;

        _settingsService.Current.SubQueue = normalized;
        _settingsService.Save();

        // Clear diff banner bound to previous sub-queue
        ActiveTodayDiff = null;
        ReevaluateNow();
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

            var fetched = await _provider.FetchSchedulesAsync();

            DateOnly todayDate = DateOnly.FromDateTime(DateTime.Now);
            if (ActiveTodayDiff is not null && ActiveTodayDiff.TargetDate != todayDate)
            {
                ActiveTodayDiff = null;
            }

            if (fetched.TryGetValue(todayDate, out var fetchedToday))
            {
                var previousToday = _todayCacheStore.TryLoad(todayDate);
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

                _todayCacheStore.Save(fetchedToday);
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
        _provider.Dispose();
    }
}
