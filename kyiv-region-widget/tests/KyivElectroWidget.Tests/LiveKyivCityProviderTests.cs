using KyivElectroWidget.Core.Models;
using KyivElectroWidget.Core.Providers;
using KyivElectroWidget.Core.Services;
using Xunit.Abstractions;

namespace KyivElectroWidget.Tests;

public sealed class LiveKyivCityProviderTests(ITestOutputHelper output)
{
    [Fact]
    public async Task KyivCityAddressLookupAndScheduleProvider_LiveApi_ResolvesAddressAndSchedule()
    {
        using var lookup = new KyivAddressLookupClient();
        using IScheduleProvider provider = new KyivCityScheduleProvider();

        try
        {
            var streets = await lookup.SearchStreetsAsync("Хрещатик");
            Assert.NotEmpty(streets);

            var street = streets.First(s => s.Value.Contains("Хрещатик", StringComparison.OrdinalIgnoreCase));
            var houses = await lookup.SearchHousesAsync(street.Id, "1/2");
            Assert.NotEmpty(houses);

            var group = await lookup.ResolveGroupAsync(street.Id, houses[0].Id);
            Assert.NotNull(group);
            Assert.True(SubQueueId.IsValid(group.QueueCode));

            var schedules = await provider.FetchSchedulesAsync();
            Assert.NotEmpty(schedules);

            var snapshot = ScheduleEvaluator.Evaluate(DateTimeOffset.Now, group.QueueCode, schedules);
            output.WriteLine($"Live Kyiv City lookup: {street.Value}, {houses[0].Value} -> Group {group.QueueCode}");
            output.WriteLine($"Live status: [{snapshot.IndicatorState}] {snapshot.Headline} — {snapshot.Subtitle}");
        }
        catch (HttpRequestException ex)
        {
            output.WriteLine($"Skipping live check due to network error: {ex.Message}");
        }
    }
}
