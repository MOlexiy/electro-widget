using System.Net.Http.Headers;
using System.Net.Security;
using System.Security.Authentication;
using CherkasyElectroWidget.Core.Models;
using CherkasyElectroWidget.Core.Parsing;

namespace CherkasyElectroWidget.Core.Services;

public sealed class TelegramFeedClient : IDisposable
{
    public const string DefaultChannelUrl = "https://t.me/s/pat_cherkasyoblenergo";

    private readonly HttpClient _httpClient;
    private readonly TelegramScheduleParser _parser;
    private readonly bool _disposeClient;

    public TelegramFeedClient(HttpClient? httpClient = null, TelegramScheduleParser? parser = null)
    {
        _disposeClient = httpClient is null;
        _httpClient = httpClient ?? CreateDefaultHttpClient();
        _parser = parser ?? new TelegramScheduleParser();
    }

    public async Task<IReadOnlyDictionary<DateOnly, DailySchedule>> FetchLatestSchedulesAsync(
        string url = DefaultChannelUrl,
        CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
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

    private static HttpClient CreateDefaultHttpClient()
    {
        var handler = new SocketsHttpHandler
        {
            AutomaticDecompression = System.Net.DecompressionMethods.All,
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
