using System.Net;
using System.Net.Security;
using System.Security.Authentication;

namespace KyivElectroWidget.Core.Services;

/// <summary>
/// Provides shared, connection-pooled <see cref="HttpClient"/> instances with strict TLS 1.2/1.3
/// and a 4 MB response buffer cap to avoid socket-pool proliferation and captive-portal OOM spikes.
/// </summary>
public static class SharedHttpFactory
{
    public const long MaxResponseBytes = 4L * 1024 * 1024; // 4 MB

    private static readonly SocketsHttpHandler SharedHandler = new()
    {
        AutomaticDecompression = DecompressionMethods.All,
        PooledConnectionLifetime = TimeSpan.FromMinutes(10),
        PooledConnectionIdleTimeout = TimeSpan.FromMinutes(2),
        MaxConnectionsPerServer = 6,
        SslOptions = new SslClientAuthenticationOptions
        {
            EnabledSslProtocols = SslProtocols.Tls12 | SslProtocols.Tls13
        }
    };

    public static HttpClient ScheduleClient { get; } = CreateScheduleClient();

    public static HttpClient ApiClient { get; } = CreateApiClient();

    private static HttpClient CreateScheduleClient()
    {
        var client = new HttpClient(SharedHandler, disposeHandler: false)
        {
            Timeout = TimeSpan.FromSeconds(15),
            MaxResponseContentBufferSize = MaxResponseBytes
        };
        client.DefaultRequestHeaders.UserAgent.ParseAdd(
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36");
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("uk-UA,uk;q=0.9,en-US;q=0.8,en;q=0.7");
        return client;
    }

    private static HttpClient CreateApiClient()
    {
        var client = new HttpClient(SharedHandler, disposeHandler: false)
        {
            Timeout = TimeSpan.FromSeconds(12),
            MaxResponseContentBufferSize = MaxResponseBytes
        };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) ElectroWidget/3.1");
        client.DefaultRequestHeaders.Accept.ParseAdd("application/json");
        return client;
    }
}
