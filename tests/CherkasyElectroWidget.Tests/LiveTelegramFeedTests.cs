using CherkasyElectroWidget.Core.Models;
using CherkasyElectroWidget.Core.Services;
using Xunit.Abstractions;

namespace CherkasyElectroWidget.Tests;

public sealed class LiveTelegramFeedTests(ITestOutputHelper output)
{
    [Fact]
    public async Task FetchLatestSchedulesAsync_LiveTelegramChannel_ParsesValidSchedules()
    {
        using var client = new TelegramFeedClient();
        IReadOnlyDictionary<DateOnly, DailySchedule> schedules;

        try
        {
            schedules = await client.FetchLatestSchedulesAsync();
        }
        catch (HttpRequestException ex)
        {
            output.WriteLine($"Skipping live check due to network error: {ex.Message}");
            return;
        }

        Assert.NotEmpty(schedules);

        foreach (var (date, schedule) in schedules.OrderBy(x => x.Key))
        {
            output.WriteLine($"TargetDate: {date:yyyy-MM-dd} | PostId: {schedule.PostId} | PublishedAt: {schedule.PublishedAt:O} | Queues present: {schedule.Queues.Count}");
            foreach (var queueId in SubQueueId.All)
            {
                var intervals = schedule.GetIntervalsForQueue(queueId);
                string text = intervals.Count == 0 ? "(відключень немає)" : string.Join(", ", intervals);
                output.WriteLine($"  {queueId}: {text}");
            }
        }

        var snapshot = ScheduleEvaluator.Evaluate(DateTimeOffset.Now, "3.1", schedules);
        output.WriteLine($"Current status for 3.1 at {snapshot.EvaluatedAt:HH:mm}: [{snapshot.IndicatorState}] {snapshot.Headline} — {snapshot.Subtitle}");
    }
}
