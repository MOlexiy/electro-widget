using CherkasyElectroWidget.Core.Models;
using CherkasyElectroWidget.Core.Services;

namespace CherkasyElectroWidget.Tests;

public sealed class ScheduleEvaluatorTests
{
    private static DailySchedule CreateSchedule(DateOnly date, string subQueue, params (string Start, string End)[] intervals)
    {
        var list = intervals
            .Select(i =>
            {
                TimeInterval.TryParse(i.Start, i.End, out var parsed);
                return parsed;
            })
            .ToList();

        var dict = new Dictionary<string, IReadOnlyList<TimeInterval>>
        {
            [subQueue] = list
        };

        return new DailySchedule(date, new DateTimeOffset(2026, 12, 17, 18, 0, 0, TimeSpan.Zero), dict);
    }

    [Fact]
    public void Evaluate_PowerOnMoreThan30MinutesBeforeOutage_ReturnsGreenAndCountdown()
    {
        var today = CreateSchedule(new DateOnly(2026, 12, 18), "3.1", ("06:00", "09:00"), ("14:00", "18:00"));
        var now = new DateTimeOffset(2026, 12, 18, 11, 45, 0, TimeSpan.FromHours(2));

        var snapshot = ScheduleEvaluator.Evaluate(now, "3.1", today, tomorrowSchedule: null);

        Assert.Equal(PowerIndicatorState.PowerOn, snapshot.IndicatorState);
        Assert.Equal("Світло є", snapshot.Headline);
        Assert.Equal("до 14:00 (2г 15хв)", snapshot.Subtitle);
        Assert.Equal(IntervalProgressState.Past, snapshot.TodayIntervals[0].ProgressState);
        Assert.Equal(IntervalProgressState.Future, snapshot.TodayIntervals[1].ProgressState);
    }

    [Fact]
    public void Evaluate_PowerOnWithin30MinutesBeforeOutage_ReturnsYellowWarning()
    {
        var today = CreateSchedule(new DateOnly(2026, 12, 18), "3.1", ("14:00", "18:00"));
        var now = new DateTimeOffset(2026, 12, 18, 13, 35, 0, TimeSpan.FromHours(2));

        var snapshot = ScheduleEvaluator.Evaluate(now, "3.1", today, tomorrowSchedule: null);

        Assert.Equal(PowerIndicatorState.OutageSoon, snapshot.IndicatorState);
        Assert.Equal("Світло є", snapshot.Headline);
        Assert.Equal("до 14:00 (25хв)", snapshot.Subtitle);
    }

    [Fact]
    public void Evaluate_InsideOutageInterval_ReturnsRedPowerOffAndCountdown()
    {
        var today = CreateSchedule(new DateOnly(2026, 12, 18), "3.1", ("12:30", "16:00"));
        var now = new DateTimeOffset(2026, 12, 18, 14, 15, 0, TimeSpan.FromHours(2));

        var snapshot = ScheduleEvaluator.Evaluate(now, "3.1", today, tomorrowSchedule: null);

        Assert.Equal(PowerIndicatorState.PowerOff, snapshot.IndicatorState);
        Assert.Equal("Немає світла", snapshot.Headline);
        Assert.Equal("до 16:00 (1г 45хв)", snapshot.Subtitle);
        Assert.Equal(IntervalProgressState.Current, snapshot.TodayIntervals[0].ProgressState);
    }

    [Fact]
    public void Evaluate_OmittedQueueOrNoRemainingOutagesToday_ReturnsUntilEndOfDay()
    {
        // Schedule exists for today, but only for 2.1 (3.1 was omitted in evening update)
        var today = CreateSchedule(new DateOnly(2026, 12, 17), "2.1", ("22:00", "24:00"));
        var now = new DateTimeOffset(2026, 12, 17, 20, 30, 0, TimeSpan.FromHours(2));

        var snapshot = ScheduleEvaluator.Evaluate(now, "3.1", today, tomorrowSchedule: null);

        Assert.Equal(PowerIndicatorState.PowerOn, snapshot.IndicatorState);
        Assert.Equal("Світло є", snapshot.Headline);
        Assert.Equal("до кінця доби", snapshot.Subtitle);
        Assert.Empty(snapshot.TodayIntervals);
    }

    [Fact]
    public void Evaluate_CrossMidnightContinuousOutage_CombinesWithTomorrowStart()
    {
        var today = CreateSchedule(new DateOnly(2026, 12, 17), "5.2", ("22:00", "24:00"));
        var tomorrow = CreateSchedule(new DateOnly(2026, 12, 18), "5.2", ("00:00", "01:00"), ("09:00", "13:00"));
        var now = new DateTimeOffset(2026, 12, 17, 22, 45, 0, TimeSpan.FromHours(2));

        var snapshot = ScheduleEvaluator.Evaluate(now, "5.2", today, tomorrow);

        Assert.Equal(PowerIndicatorState.PowerOff, snapshot.IndicatorState);
        Assert.Equal("Немає світла", snapshot.Headline);
        Assert.Equal("до 01:00 (2г 15хв)", snapshot.Subtitle);
    }
}
