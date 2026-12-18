using System.Windows.Threading;
using CherkasyElectroWidget.Core.Models;
using CherkasyElectroWidget.Core.Services;

namespace CherkasyElectroWidget.App.Services;

public sealed class ScheduleCoordinator : IDisposable
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan EvaluationTickInterval = TimeSpan.FromSeconds(15);

    private readonly SettingsService _settingsService;
    private readonly TelegramFeedClient _feedClient;
    private readonly DispatcherTimer _pollTimer;
    private readonly DispatcherTimer _evaluationTimer;
    private readonly SemaphoreSlim _refreshLock = new(1, 1);

    private IReadOnlyDictionary<DateOnly, DailySchedule> _latestSchedules =
        new Dictionary<DateOnly, DailySchedule>();

    public PowerStatusSnapshot CurrentSnapshot { get; private set; }
    public DateTimeOffset? LastSuccessfulPollAt { get; private set; }
    public string? LastErrorMessage { get; private set; }
    public bool IsRefreshing { get; private set; }

    public event EventHandler? StateChanged;

    public ScheduleCoordinator(SettingsService settingsService, TelegramFeedClient? feedClient = null)
    {
        _settingsService = settingsService;
        _feedClient = feedClient ?? new TelegramFeedClient();

        CurrentSnapshot = ScheduleEvaluator.Evaluate(
            DateTimeOffset.Now,
            _settingsService.Current.SubQueue,
            _latestSchedules);

        _pollTimer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = PollInterval
        };
        _pollTimer.Tick += async (_, _) => await RefreshFromTelegramAsync();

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
        _ = RefreshFromTelegramAsync();
    }

    public void SetSubQueue(string subQueue)
    {
        if (!SubQueueId.IsValid(subQueue))
            return;

        _settingsService.Current.SubQueue = subQueue;
        _settingsService.Save();
        ReevaluateNow();
    }

    public void SetShowOnlyRemainingToday(bool onlyRemaining)
    {
        _settingsService.Current.ShowOnlyRemainingToday = onlyRemaining;
        _settingsService.Save();
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public async Task RefreshFromTelegramAsync()
    {
        if (!await _refreshLock.WaitAsync(0))
            return;

        try
        {
            IsRefreshing = true;
            StateChanged?.Invoke(this, EventArgs.Empty);

            var fetched = await _feedClient.FetchLatestSchedulesAsync();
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
        }
    }

    public void ReevaluateNow()
    {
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
        _feedClient.Dispose();
    }
}
