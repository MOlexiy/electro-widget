using System.Net;
using System.Text;
using KyivElectroWidget.Core.Models;
using KyivElectroWidget.Core.Parsing;
using KyivElectroWidget.Core.Providers;
using KyivElectroWidget.Core.Regions;

namespace KyivElectroWidget.Tests;

public sealed class RegionCatalogTests
{
    private sealed class StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> handler) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(handler(request));
    }

    [Fact]
    public void RegionCatalog_All23Providers_AreWellFormedAndUnique()
    {
        Assert.Equal(23, RegionCatalog.All.Count);

        var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var reg in RegionCatalog.All)
        {
            Assert.True(seenIds.Add(reg.ProviderId), $"Duplicate ProviderId: {reg.ProviderId}");
            Assert.False(string.IsNullOrWhiteSpace(reg.RegionName));
            Assert.False(string.IsNullOrWhiteSpace(reg.OperatorName));
            Assert.False(string.IsNullOrWhiteSpace(reg.DisplayName));
            Assert.False(string.IsNullOrWhiteSpace(reg.ShortBadgePrefix));
            Assert.False(string.IsNullOrWhiteSpace(reg.PrimaryUrl));
            Assert.NotEmpty(reg.AvailableQueues);
            Assert.True(RegionCatalog.IsValidQueueForRegion(reg.ProviderId, reg.DefaultSubQueue));

            using var provider = RegionCatalog.CreateProvider(reg.ProviderId);
            Assert.Equal(reg.ProviderId, provider.ProviderId);
            Assert.Equal(reg.DisplayName, provider.DisplayName);
        }
    }

    [Fact]
    public void KyivRegionScheduleParser_ParsesChernivtsiIntegerQueuesAndDnipro18Queues()
    {
        var parser = new KyivRegionScheduleParser();

        // Chernivtsi integer queues "1".."12"
        const string chernivtsiJson = """
            {
              "regionId": "chernivtsi",
              "lastUpdated": "2026-12-19T22:00:00Z",
              "fact": {
                "data": {
                  "1797717600": {
                    "1": { "1": "no", "2": "first", "3": "yes" },
                    "12": { "10": "second", "11": "no" }
                  }
                }
              }
            }
            """;

        var cvSchedules = parser.ParseSchedulesByDate(chernivtsiJson);
        var cvDay = Assert.Single(cvSchedules.Values);
        Assert.Equal("00:00 - 01:30", Assert.Single(cvDay.GetIntervalsForQueue("1")).ToString());
        Assert.Equal("09:30 - 11:00", Assert.Single(cvDay.GetIntervalsForQueue("12")).ToString());

        // Dnipro DnEM 18 queues (GPV1.1..GPV18.1)
        const string dniproJson = """
            {
              "regionId": "dnipro",
              "lastUpdated": "2026-12-19T22:00:00Z",
              "fact": {
                "data": {
                  "1797717600": {
                    "GPV18.1": { "14": "no", "15": "first" }
                  }
                }
              }
            }
            """;

        var dpSchedules = parser.ParseSchedulesByDate(dniproJson);
        var dpDay = Assert.Single(dpSchedules.Values);
        Assert.Equal("13:00 - 14:30", Assert.Single(dpDay.GetIntervalsForQueue("18.1")).ToString());
    }

    [Fact]
    public async Task CatalogScheduleProvider_FallsBackAutomaticallyWhenPrimaryReturns503()
    {
        const string validFallbackJson = """
            {
              "regionId": "vinnytsia",
              "lastUpdated": "2026-12-19T22:00:00Z",
              "fact": {
                "data": {
                  "1797717600": {
                    "GPV2.1": { "8": "no", "9": "no" }
                  }
                }
              }
            }
            """;

        var vinnytsia = RegionCatalog.GetById("vinnytsia");
        int callCount = 0;

        using var http = new HttpClient(new StubHttpMessageHandler(req =>
        {
            callCount++;
            if (req.RequestUri!.ToString() == vinnytsia.PrimaryUrl)
            {
                return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
            }

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(validFallbackJson, Encoding.UTF8, "application/json")
            };
        }));

        using var provider = new CatalogScheduleProvider(vinnytsia, http);
        var schedules = await provider.FetchSchedulesAsync();

        Assert.Equal(2, callCount);
        var day = Assert.Single(schedules.Values);
        Assert.Equal("07:00 - 09:00", Assert.Single(day.GetIntervalsForQueue("2.1")).ToString());
    }

    [Fact]
    public void SavedLocationProfile_FormatsUkraineWideRegionsAndDniproCityAddress()
    {
        var lviv = new SavedLocationProfile("l1", null, "lviv", "2.1");
        Assert.Equal("Львів 2.1", lviv.TaskbarLabel);
        Assert.Equal("Група 2.1", lviv.PopupHeaderTitle);
        Assert.Equal("Львівська обл., гр. 2.1", lviv.MenuTitle);

        var chernivtsi = new SavedLocationProfile("c1", "Батьки", "chernivtsi", "5");
        Assert.Equal("Батьки", chernivtsi.TaskbarLabel);
        Assert.Equal("Батьки • Група 5", chernivtsi.PopupHeaderTitle);
        Assert.Equal("Батьки — Чернівецька обл., гр. 5", chernivtsi.MenuTitle);

        var dniproAddr = new SavedLocationProfile(
            Id: "d1",
            CustomLabel: null,
            ProviderId: "dnipro-dnem",
            SubQueue: "1.1",
            StreetId: 355,
            StreetName: "вул. Яворницького",
            HouseId: 14368,
            HouseName: "16",
            IsPrimary: false,
            AddressDisplayMode: CityAddressDisplayMode.AddressAndGroup,
            CityId: 6,
            CityName: "м. Дніпро");

        Assert.True(dniproAddr.IsCityAddress);
        Assert.Equal("Яворницького 16 (1.1)", dniproAddr.TaskbarLabel);
        Assert.Equal("м. Дніпро, вул. Яворницького, 16 (гр. 1.1)", dniproAddr.PopupHeaderTitle);

        var dniproGroupOnly = dniproAddr with { AddressDisplayMode = CityAddressDisplayMode.GroupOnly };
        Assert.Equal("Дніпро 1.1", dniproGroupOnly.TaskbarLabel);
        Assert.Equal("Група 1.1", dniproGroupOnly.PopupHeaderTitle);
    }
}
