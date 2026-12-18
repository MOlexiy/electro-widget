using System.Net;
using System.Net.Http.Headers;
using System.Net.Security;
using System.Security.Authentication;
using KyivElectroWidget.Core.Models;
using KyivElectroWidget.Core.Parsing;

namespace KyivElectroWidget.Core.Providers;

public sealed class KyivRegionJsonProvider : IScheduleProvider
{
    public const string DefaultEndpointUrl =
        "https://raw.githubusercontent.com/uapowerguardkit/outage-data-ua/main/data/kyiv-region.json";

    private readonly HttpClient _httpClient;
    private readonly KyivRegionScheduleParser _parser;
    private readonly string _endpointUrl;
    private readonly bool _disposeClient;

    public string ProviderId => "kyiv";
    public string DisplayName => "ДТЕК КРЕМ (Київська обл.)";
    public string ShortBadgePrefix => "Крем";
    public string DefaultSubQueue => "5.1";
    public string SourceDescription => "outage-data-ua/kyiv-region.json";

    public KyivRegionJsonProvider(
        HttpClient? httpClient = null,
        KyivRegionScheduleParser? parser = null,
        string endpointUrl = DefaultEndpointUrl)
    {
        _disposeClient = httpClient is null;
        _httpClient = httpClient ?? CreateDefaultClient();
        _parser = parser ?? new KyivRegionScheduleParser();
        _endpointUrl = endpointUrl;
    }

    public async Task<IReadOnlyDictionary<DateOnly, DailySchedule>> FetchSchedulesAsync(
        CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, _endpointUrl);
        request.Headers.CacheControl = new CacheControlHeaderValue { NoCache = true, NoStore = true };
        request.Headers.Pragma.ParseAdd("no-cache");

        using var response = await _httpClient.SendAsync(
            request,
            HttpCompletionOption.ResponseContentRead,
            cancellationToken).ConfigureAwait(false);

        response.EnsureSuccessStatusCode();

        string json = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        return _parser.ParseSchedulesByDate(json);
    }

    private static HttpClient CreateDefaultClient()
    {
        var handler = new SocketsHttpHandler
        {
            AutomaticDecompression = DecompressionMethods.All,
            PooledConnectionLifetime = TimeSpan.FromMinutes(10),
            SslOptions = new SslClientAuthenticationOptions
            {
                EnabledSslProtocols = SslProtocols.Tls12 | SslProtocols.Tls13
            }
        };

        var client = new HttpClient(handler)
        {
            Timeout = TimeSpan.FromSeconds(15)
        };

        client.DefaultRequestHeaders.UserAgent.ParseAdd(
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) KyivElectroWidget/1.0");
        return client;
    }

    public void Dispose()
    {
        if (_disposeClient)
        {
            _httpClient.Dispose();
        }
    }
}
