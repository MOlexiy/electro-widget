using System.Net;
using System.Net.Http.Headers;
using System.Net.Security;
using System.Security.Authentication;
using KyivElectroWidget.Core.Models;
using KyivElectroWidget.Core.Parsing;

namespace KyivElectroWidget.Core.Providers;

public sealed class CherkasyTelegramProvider : IScheduleProvider
{
    public const string DefaultChannelUrl = "https://t.me/s/pat_cherkasyoblenergo";

    private readonly HttpClient _httpClient;
    private readonly TelegramScheduleParser _parser;
    private readonly string _channelUrl;
    private readonly bool _disposeClient;

    public string ProviderId => "cherkasy";
    public string DisplayName => "АТ «Черкасиобленерго» (Черкаська обл.)";
    public string ShortBadgePrefix => "Черкаси";
    public string DefaultSubQueue => "1.1";
    public string SourceDescription => "t.me/pat_cherkasyoblenergo";

    public CherkasyTelegramProvider(
        HttpClient? httpClient = null,
        TelegramScheduleParser? parser = null,
        string channelUrl = DefaultChannelUrl)
    {
        _disposeClient = httpClient is null;
        _httpClient = httpClient ?? CreateDefaultClient();
        _parser = parser ?? new TelegramScheduleParser();
        _channelUrl = channelUrl;
    }

    public async Task<IReadOnlyDictionary<DateOnly, DailySchedule>> FetchSchedulesAsync(
        CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, _channelUrl);
        request.Headers.CacheControl = new CacheControlHeaderValue { NoCache = true, NoStore = true };
        request.Headers.Pragma.ParseAdd("no-cache");

        using var response = await _httpClient.SendAsync(
            request,
            HttpCompletionOption.ResponseContentRead,
            cancellationToken).ConfigureAwait(false);

        response.EnsureSuccessStatusCode();

        string html = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        return _parser.ParseLatestSchedulesByDate(html);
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
