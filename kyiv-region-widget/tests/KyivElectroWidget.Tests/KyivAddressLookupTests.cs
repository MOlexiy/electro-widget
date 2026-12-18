using System.Net;
using System.Text;
using KyivElectroWidget.Core.Models;
using KyivElectroWidget.Core.Parsing;
using KyivElectroWidget.Core.Services;

namespace KyivElectroWidget.Tests;

public sealed class KyivAddressLookupTests
{
    private sealed class StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> responder)
        : HttpMessageHandler
    {
        public Uri? LastRequestUri { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            LastRequestUri = request.RequestUri;
            return Task.FromResult(responder(request));
        }
    }

    [Fact]
    public async Task KyivAddressLookupClient_SearchStreetsHousesAndGroup_ParsesResponsesCorrectly()
    {
        var handler = new StubHttpMessageHandler(req =>
        {
            string url = req.RequestUri!.ToString();
            if (url.Contains("/streets?"))
            {
                return JsonResponse("""[{"id":911,"value":"вул. Хрещатик"}]""");
            }
            if (url.Contains("/houses?"))
            {
                return JsonResponse("""[{"id":55093,"value":"1/2"},{"id":55486,"value":"22"}]""");
            }
            if (url.Contains("/group?"))
            {
                return JsonResponse("""{"group":19,"subgroup":1}""");
            }
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        using var httpClient = new HttpClient(handler);
        using var client = new KyivAddressLookupClient(httpClient);

        var streets = await client.SearchStreetsAsync("Хрещ");
        var street = Assert.Single(streets);
        Assert.Equal(911, street.Id);
        Assert.Equal("вул. Хрещатик", street.Value);

        var houses = await client.SearchHousesAsync(911, "1/2");
        Assert.Equal(2, houses.Count);
        Assert.Equal(55093, houses[0].Id);
        Assert.Contains("streetId=911", handler.LastRequestUri!.Query);
        Assert.Contains("query=1%2F2", handler.LastRequestUri!.Query);

        var group = await client.ResolveGroupAsync(911, 55093);
        Assert.NotNull(group);
        Assert.Equal("19.1", group.QueueCode);
    }

    [Fact]
    public void ShortAddressFormatter_StripsPrefixesAndFormatsCompactly()
    {
        Assert.Equal("Хрещатик 1/2", ShortAddressFormatter.FormatCompactTaskbarLabel("вул. Хрещатик", "1/2"));
        Assert.Equal("Берестейський 45А", ShortAddressFormatter.FormatCompactTaskbarLabel("пр-т Берестейський", "45А"));
        Assert.Equal("вул. Хрещатик, 1/2", ShortAddressFormatter.FormatFullAddress("вул. Хрещатик", "1/2"));
    }

    [Fact]
    public void KyivRegionScheduleParser_Supports60KyivCityFallbackQueues()
    {
        string fallbackKyivJson = """
        {
          "lastUpdated": "2026-12-18T19:00:00Z",
          "fact": {
            "data": {
              "1797544800": {
                "GPV31.1": { "8": "second", "9": "no" },
                "GPV60.1": { "23": "no", "24": "no" }
              }
            },
            "update": "18.12.2026 19:00"
          }
        }
        """;

        var parser = new KyivRegionScheduleParser();
        var dec18 = parser.ParseSchedulesByDate(fallbackKyivJson)[new DateOnly(2026, 12, 18)];

        Assert.Equal("07:30 - 09:00", Assert.Single(dec18.GetIntervalsForQueue("31.1")).ToString());
        Assert.Equal("22:00 - 24:00", Assert.Single(dec18.GetIntervalsForQueue("60.1")).ToString());
    }

    private static HttpResponseMessage JsonResponse(string json) =>
        new(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };
}
