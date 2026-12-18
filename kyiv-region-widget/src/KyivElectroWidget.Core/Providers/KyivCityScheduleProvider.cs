using System.Net;
using System.Net.Http.Headers;
using System.Net.Security;
using System.Security.Authentication;
using KyivElectroWidget.Core.Models;
using KyivElectroWidget.Core.Parsing;

namespace KyivElectroWidget.Core.Providers;

public sealed class KyivCityScheduleProvider : IScheduleProvider
{
    public const string PrimaryYasnoEndpointUrl =
        "https://app.yasno.ua/api/blackout-service/public/shutdowns/regions/25/dsos/902/planned-outages";

    public const string FallbackGitHubEndpointUrl =
        "https://raw.githubusercontent.com/uapowerguardkit/outage-data-ua/main/data/kyiv.json";

    private readonly HttpClient _httpClient;
    private readonly YasnoPlannedOutagesParser _yasnoParser;
    private readonly KyivRegionScheduleParser _fallbackParser;
    private readonly string _primaryUrl;
    private readonly string _fallbackUrl;
    private readonly bool _disposeClient;

    public string ProviderId => "kyiv-city";
    public string DisplayName => "ДТЕК КЕМ (м. Київ)";
    public string ShortBadgePrefix => "Київ";
    public string DefaultSubQueue => "1.1";
    public string SourceDescription => "app.yasno.ua (ДТЕК КЕМ)";

    public KyivCityScheduleProvider(
        HttpClient? httpClient = null,
        YasnoPlannedOutagesParser? yasnoParser = null,
        KyivRegionScheduleParser? fallbackParser = null,
        string primaryUrl = PrimaryYasnoEndpointUrl,
        string fallbackUrl = FallbackGitHubEndpointUrl)
    {
        _disposeClient = httpClient is null;
        _httpClient = httpClient ?? CreateDefaultClient();
        _yasnoParser = yasnoParser ?? new YasnoPlannedOutagesParser();
        _fallbackParser = fallbackParser ?? new KyivRegionScheduleParser();
        _primaryUrl = primaryUrl;
        _fallbackUrl = fallbackUrl;
    }

    public async Task<IReadOnlyDictionary<DateOnly, DailySchedule>> FetchSchedulesAsync(
        CancellationToken cancellationToken = default)
    {
        try
        {
            string yasnoJson = await FetchJsonAsync(_primaryUrl, cancellationToken).ConfigureAwait(false);
            var parsed = _yasnoParser.ParseSchedulesByDate(yasnoJson);
            if (parsed.Count > 0)
                return parsed;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
        {
            // Fall through to outage-data-ua mirror for Kyiv City (kyiv.json)
        }

        string fallbackJson = await FetchJsonAsync(_fallbackUrl, cancellationToken).ConfigureAwait(false);
        return _fallbackParser.ParseSchedulesByDate(fallbackJson);
    }

    private async Task<string> FetchJsonAsync(string url, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.CacheControl = new CacheControlHeaderValue { NoCache = true, NoStore = true };
        request.Headers.Pragma.ParseAdd("no-cache");

        using var response = await _httpClient.SendAsync(
            request,
            HttpCompletionOption.ResponseContentRead,
            cancellationToken).ConfigureAwait(false);

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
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

        client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) KyivElectroWidget/1.3");
        client.DefaultRequestHeaders.Accept.ParseAdd("application/json");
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
