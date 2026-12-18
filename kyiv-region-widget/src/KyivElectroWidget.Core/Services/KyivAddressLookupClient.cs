using System.Net;
using System.Net.Security;
using System.Security.Authentication;
using System.Text.Json;
using KyivElectroWidget.Core.Models;

namespace KyivElectroWidget.Core.Services;

public sealed class KyivAddressLookupClient : IDisposable
{
    public const string BaseApiUrl = "https://app.yasno.ua/api/blackout-service/public/shutdowns";
    public const int KyivRegionId = 25;
    public const int DtekKemDsoId = 902;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly HttpClient _httpClient;
    private readonly bool _disposeClient;

    public KyivAddressLookupClient(HttpClient? httpClient = null)
    {
        _disposeClient = httpClient is null;
        _httpClient = httpClient ?? CreateDefaultClient();
    }

    public async Task<IReadOnlyList<AddressLookupItem>> SearchStreetsAsync(
        string query,
        CancellationToken cancellationToken = default)
    {
        string trimmed = (query ?? string.Empty).Trim();
        if (trimmed.Length < 2)
            return [];

        string url = $"{BaseApiUrl}/addresses/v2/streets?regionId={KyivRegionId}&query={Uri.EscapeDataString(trimmed)}&dsoId={DtekKemDsoId}";
        using var response = await _httpClient.GetAsync(url, cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();

        string json = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        var items = JsonSerializer.Deserialize<List<AddressLookupItem>>(json, JsonOptions);
        return items ?? [];
    }

    public async Task<IReadOnlyList<AddressLookupItem>> SearchHousesAsync(
        int streetId,
        string query = "",
        CancellationToken cancellationToken = default)
    {
        string trimmed = (query ?? string.Empty).Trim();
        string url = $"{BaseApiUrl}/addresses/v2/houses?regionId={KyivRegionId}&streetId={streetId}&query={Uri.EscapeDataString(trimmed)}&dsoId={DtekKemDsoId}";
        using var response = await _httpClient.GetAsync(url, cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();

        string json = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        var items = JsonSerializer.Deserialize<List<AddressLookupItem>>(json, JsonOptions);
        return items ?? [];
    }

    public async Task<ResolvedAddressGroup?> ResolveGroupAsync(
        int streetId,
        int houseId,
        CancellationToken cancellationToken = default)
    {
        string url = $"{BaseApiUrl}/addresses/v2/group?regionId={KyivRegionId}&streetId={streetId}&houseId={houseId}&dsoId={DtekKemDsoId}";
        using var response = await _httpClient.GetAsync(url, cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();

        string json = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        var resolved = JsonSerializer.Deserialize<ResolvedAddressGroup>(json, JsonOptions);
        if (resolved is null || resolved.Group <= 0 || resolved.Subgroup <= 0)
            return null;

        return resolved;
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
            Timeout = TimeSpan.FromSeconds(12)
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
