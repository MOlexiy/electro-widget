using KyivElectroWidget.Core.Models;
using KyivElectroWidget.Core.Providers;
using KyivElectroWidget.Core.Services;
using Xunit.Abstractions;

namespace KyivElectroWidget.Tests;

public sealed class LiveKyivRegionProviderTests(ITestOutputHelper output)
{
    [Fact]
    public async Task KyivRegionJsonProvider_LiveEndpoint_ParsesGroup51AndAllQueues()
    {
        using IScheduleProvider provider = new KyivRegionJsonProvider();
        IReadOnlyDictionary<DateOnly, DailySchedule> schedules;

        try
        {
            schedules = await provider.FetchSchedulesAsync();
        }
        catch (HttpRequestException ex)
        {
            output.WriteLine($"Skipping live check due to network error: {ex.Message}");
            return;
        }

        Assert.NotEmpty(schedules);

        foreach (var (date, schedule) in schedules.OrderBy(x => x.Key))
        {
            output.WriteLine($"[{provider.DisplayName}] Date: {date:yyyy-MM-dd} | Updated: {schedule.PublishedAt:O} | Queues: {schedule.Queues.Count}");
            foreach (var queueId in SubQueueId.All)
            {
                var intervals = schedule.GetIntervalsForQueue(queueId);
                string text = intervals.Count == 0 ? "(відключень немає)" : string.Join(", ", intervals);
                output.WriteLine($"  GPV{queueId}: {text}");
            }
        }

        var snapshot = ScheduleEvaluator.Evaluate(DateTimeOffset.Now, provider.DefaultSubQueue, schedules);
        output.WriteLine($"Live status for {provider.ShortBadgePrefix} {provider.DefaultSubQueue}: [{snapshot.IndicatorState}] {snapshot.Headline} — {snapshot.Subtitle}");
    }
}
