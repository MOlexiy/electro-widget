using System.Net;
using System.Net.Http.Headers;
using System.Net.Security;
using System.Security.Authentication;
using KyivElectroWidget.Core.Models;
using KyivElectroWidget.Core.Parsing;
using KyivElectroWidget.Core.Regions;

namespace KyivElectroWidget.Core.Providers;

public sealed class CatalogScheduleProvider : IScheduleProvider
{
    private readonly RegionDefinition _region;
    private readonly HttpClient _httpClient;
    private readonly KyivRegionScheduleParser _factParser;
    private readonly YasnoPlannedOutagesParser _yasnoParser;
    private readonly TelegramScheduleParser _telegramParser;
    private readonly bool _disposeClient;

    public string ProviderId => _region.ProviderId;
    public string DisplayName => _region.DisplayName;
    public string ShortBadgePrefix => _region.ShortBadgePrefix;
    public string DefaultSubQueue => _region.DefaultSubQueue;
    public string SourceDescription => _region.SourceDescription;

    public CatalogScheduleProvider(
        RegionDefinition region,
        HttpClient? httpClient = null,
        KyivRegionScheduleParser? factParser = null,
        YasnoPlannedOutagesParser? yasnoParser = null,
        TelegramScheduleParser? telegramParser = null)
    {
        _region = region;
        _disposeClient = httpClient is null;
        _httpClient = httpClient ?? CreateDefaultClient();
        _factParser = factParser ?? new KyivRegionScheduleParser();
        _yasnoParser = yasnoParser ?? new YasnoPlannedOutagesParser();
        _telegramParser = telegramParser ?? new TelegramScheduleParser();
    }

    public async Task<IReadOnlyDictionary<DateOnly, DailySchedule>> FetchSchedulesAsync(
        CancellationToken cancellationToken = default)
    {
        Exception? primaryError = null;

        try
        {
            string primaryPayload = await FetchTextAsync(_region.PrimaryUrl, cancellationToken).ConfigureAwait(false);
            var parsed = ParsePrimary(primaryPayload);
            if (parsed.Count > 0 || string.IsNullOrWhiteSpace(_region.FallbackUrl))
                return parsed;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
        {
            primaryError = ex;
            if (string.IsNullOrWhiteSpace(_region.FallbackUrl))
                throw;
        }

        if (!string.IsNullOrWhiteSpace(_region.FallbackUrl))
        {
            try
            {
                string fallbackJson = await FetchTextAsync(_region.FallbackUrl, cancellationToken).ConfigureAwait(false);
                return _factParser.ParseSchedulesByDate(fallbackJson);
            }
            catch when (primaryError is not null)
            {
                throw primaryError;
            }
        }

        return new Dictionary<DateOnly, DailySchedule>();
    }

    private IReadOnlyDictionary<DateOnly, DailySchedule> ParsePrimary(string payload) =>
        _region.SourceKind switch
        {
            RegionSourceKind.YasnoWithFactFallback => _yasnoParser.ParseSchedulesByDate(payload),
            RegionSourceKind.TelegramWithFactFallback => _telegramParser.ParseLatestSchedulesByDate(payload),
            _ => _factParser.ParseSchedulesByDate(payload)
        };

    private async Task<string> FetchTextAsync(string url, CancellationToken cancellationToken)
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

        client.DefaultRequestHeaders.UserAgent.ParseAdd(
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36");
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("uk-UA,uk;q=0.9,en-US;q=0.8,en;q=0.7");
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
