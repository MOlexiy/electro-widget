using KyivElectroWidget.Core.Models;
using KyivElectroWidget.Core.Services;

namespace KyivElectroWidget.Tests;

public sealed class ScheduleDiffCalculatorTests
{
    private static IReadOnlyList<TimeInterval> ParseRanges(params string[] ranges) =>
        ranges.Select(r =>
        {
            Assert.True(TimeInterval.TryParseRange(r, out var interval));
            return interval;
        }).ToList();

    [Fact]
    public void Calculate_IdenticalSchedules_ReturnsUnchanged()
    {
        var oldIntervals = ParseRanges("08:30 - 11:00", "14:30 - 20:00");
        var newIntervals = ParseRanges("08:30 - 11:00", "14:30 - 20:00");

        var diff = ScheduleDiffCalculator.Calculate(new DateOnly(2026, 12, 18), "5.1", oldIntervals, newIntervals);

        Assert.False(diff.HasChanges);
        Assert.Equal(ScheduleChangeSeverity.Unchanged, diff.Severity);
        Assert.Equal(0, diff.DeltaOutageMinutes);
        Assert.Empty(diff.AddedOutageIntervals);
        Assert.Empty(diff.CancelledOutageIntervals);
    }

    [Fact]
    public void Calculate_CancelledAndShortenedOutages_ReturnsImprovedWithNegativeDelta()
    {
        // Old: 08:30-11:00 (150m) + 14:30-20:00 (330m) = 480m
        // New: 14:30-18:00 (210m) -> 270m less outage (+4h 30m more power!)
        var oldIntervals = ParseRanges("08:30 - 11:00", "14:30 - 20:00");
        var newIntervals = ParseRanges("14:30 - 18:00");

        var diff = ScheduleDiffCalculator.Calculate(new DateOnly(2026, 12, 18), "5.1", oldIntervals, newIntervals);

        Assert.True(diff.HasChanges);
        Assert.Equal(ScheduleChangeSeverity.Improved, diff.Severity);
        Assert.Equal(480, diff.OldTotalOutageMinutes);
        Assert.Equal(210, diff.NewTotalOutageMinutes);
        Assert.Equal(-270, diff.DeltaOutageMinutes);

        Assert.Empty(diff.AddedOutageIntervals);
        Assert.Equal(2, diff.CancelledOutageIntervals.Count);
        Assert.Equal("08:30 - 11:00", diff.CancelledOutageIntervals[0].ToString());
        Assert.Equal("18:00 - 20:00", diff.CancelledOutageIntervals[1].ToString());
        Assert.Contains("+4г 30хв", diff.FormatHeadline());
    }

    [Fact]
    public void Calculate_AddedAndExtendedOutages_ReturnsWorsenedWithPositiveDelta()
    {
        // Old: 08:30-11:00 (150m)
        // New: 08:00-11:30 (210m) + 18:00-20:00 (120m) = 330m (+180m = +3h without power)
        var oldIntervals = ParseRanges("08:30 - 11:00");
        var newIntervals = ParseRanges("08:00 - 11:30", "18:00 - 20:00");

        var diff = ScheduleDiffCalculator.Calculate(new DateOnly(2026, 12, 18), "5.1", oldIntervals, newIntervals);

        Assert.True(diff.HasChanges);
        Assert.Equal(ScheduleChangeSeverity.Worsened, diff.Severity);
        Assert.Equal(180, diff.DeltaOutageMinutes);
        Assert.Empty(diff.CancelledOutageIntervals);

        Assert.Equal(3, diff.AddedOutageIntervals.Count);
        Assert.Equal("08:00 - 08:30", diff.AddedOutageIntervals[0].ToString());
        Assert.Equal("11:00 - 11:30", diff.AddedOutageIntervals[1].ToString());
        Assert.Equal("18:00 - 20:00", diff.AddedOutageIntervals[2].ToString());
        Assert.Contains("+3г без світла", diff.FormatHeadline());
    }

    [Fact]
    public void Calculate_ShiftedIntervalsWithEqualDuration_ReturnsShiftedSeverity()
    {
        var oldIntervals = ParseRanges("10:00 - 12:00");
        var newIntervals = ParseRanges("14:00 - 16:00");

        var diff = ScheduleDiffCalculator.Calculate(new DateOnly(2026, 12, 18), "5.1", oldIntervals, newIntervals);

        Assert.True(diff.HasChanges);
        Assert.Equal(ScheduleChangeSeverity.Shifted, diff.Severity);
        Assert.Equal(0, diff.DeltaOutageMinutes);
        Assert.Equal("14:00 - 16:00", Assert.Single(diff.AddedOutageIntervals).ToString());
        Assert.Equal("10:00 - 12:00", Assert.Single(diff.CancelledOutageIntervals).ToString());
    }

    [Fact]
    public void TodayScheduleCacheStore_SaveAndTryLoad_RoundTripsSameDayAndRejectsStaleDay()
    {
        string tempPath = Path.Combine(Path.GetTempPath(), $"kyiv_cache_test_{Guid.NewGuid():N}.json");
        try
        {
            var store = new TodayScheduleCacheStore(tempPath);
            var targetDate = new DateOnly(2026, 12, 18);
            var queues = new Dictionary<string, IReadOnlyList<TimeInterval>>
            {
                ["5.1"] = ParseRanges("08:30 - 11:00", "14:30 - 20:00")
            };
            var schedule = new DailySchedule(targetDate, DateTimeOffset.UtcNow, queues);

            store.Save(schedule);

            var loadedToday = store.TryLoad(targetDate);
            Assert.NotNull(loadedToday);
            Assert.Equal(2, loadedToday.GetIntervalsForQueue("5.1").Count);
            Assert.Equal("08:30 - 11:00", loadedToday.GetIntervalsForQueue("5.1")[0].ToString());

            // Next day should ignore yesterday's cache
            var loadedTomorrow = store.TryLoad(targetDate.AddDays(1));
            Assert.Null(loadedTomorrow);
        }
        finally
        {
            if (File.Exists(tempPath))
            {
                File.Delete(tempPath);
            }
        }
    }
}
