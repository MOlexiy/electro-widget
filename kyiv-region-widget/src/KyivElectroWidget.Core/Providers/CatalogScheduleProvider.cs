using KyivElectroWidget.Core.Models;
using KyivElectroWidget.Core.Parsing;
using KyivElectroWidget.Core.Regions;
using KyivElectroWidget.Core.Services;

namespace KyivElectroWidget.Core.Providers;

public sealed class CatalogScheduleProvider : IScheduleProvider
{
    private static readonly KyivRegionScheduleParser DefaultFactParser = new();
    private static readonly YasnoPlannedOutagesParser DefaultYasnoParser = new();
    private static readonly TelegramScheduleParser DefaultTelegramParser = new();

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
        _disposeClient = false;
        _httpClient = httpClient ?? SharedHttpFactory.ScheduleClient;
        _factParser = factParser ?? DefaultFactParser;
        _yasnoParser = yasnoParser ?? DefaultYasnoParser;
        _telegramParser = telegramParser ?? DefaultTelegramParser;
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
        request.Headers.CacheControl = new System.Net.Http.Headers.CacheControlHeaderValue { NoCache = true, NoStore = true };
        request.Headers.Pragma.ParseAdd("no-cache");

        using var response = await _httpClient.SendAsync(
            request,
            HttpCompletionOption.ResponseContentRead,
            cancellationToken).ConfigureAwait(false);

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
    }

    public void Dispose()
    {
        if (_disposeClient)
        {
            _httpClient.Dispose();
        }
    }
}
