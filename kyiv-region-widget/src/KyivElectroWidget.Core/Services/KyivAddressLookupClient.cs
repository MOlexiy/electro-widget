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

    public async Task<IReadOnlyList<AddressLookupItem>> SearchCitiesAsync(
        int regionId,
        int dsoId,
        string query,
        CancellationToken cancellationToken = default)
    {
        string trimmed = (query ?? string.Empty).Trim();
        if (trimmed.Length < 2)
            return [];

        string url = $"{BaseApiUrl}/addresses/v2/cities?regionId={regionId}&query={Uri.EscapeDataString(trimmed)}&dsoId={dsoId}";
        using var response = await _httpClient.GetAsync(url, cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();

        string json = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        var items = JsonSerializer.Deserialize<List<AddressLookupItem>>(json, JsonOptions);
        return items ?? [];
    }

    public Task<IReadOnlyList<AddressLookupItem>> SearchStreetsAsync(
        string query,
        CancellationToken cancellationToken = default) =>
        SearchStreetsAsync(KyivRegionId, DtekKemDsoId, cityId: null, query, cancellationToken);

    public async Task<IReadOnlyList<AddressLookupItem>> SearchStreetsAsync(
        int regionId,
        int dsoId,
        int? cityId,
        string query,
        CancellationToken cancellationToken = default)
    {
        string trimmed = (query ?? string.Empty).Trim();
        if (trimmed.Length < 2)
            return [];

        string cityParam = cityId is > 0 ? $"&cityId={cityId.Value}" : string.Empty;
        string url = $"{BaseApiUrl}/addresses/v2/streets?regionId={regionId}{cityParam}&query={Uri.EscapeDataString(trimmed)}&dsoId={dsoId}";
        using var response = await _httpClient.GetAsync(url, cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();

        string json = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        var items = JsonSerializer.Deserialize<List<AddressLookupItem>>(json, JsonOptions);
        return items ?? [];
    }

    public Task<IReadOnlyList<AddressLookupItem>> SearchHousesAsync(
        int streetId,
        string query = "",
        CancellationToken cancellationToken = default) =>
        SearchHousesAsync(KyivRegionId, DtekKemDsoId, cityId: null, streetId, query, cancellationToken);

    public async Task<IReadOnlyList<AddressLookupItem>> SearchHousesAsync(
        int regionId,
        int dsoId,
        int? cityId,
        int streetId,
        string query = "",
        CancellationToken cancellationToken = default)
    {
        string trimmed = (query ?? string.Empty).Trim();
        string cityParam = cityId is > 0 ? $"&cityId={cityId.Value}" : string.Empty;
        string url = $"{BaseApiUrl}/addresses/v2/houses?regionId={regionId}{cityParam}&streetId={streetId}&query={Uri.EscapeDataString(trimmed)}&dsoId={dsoId}";
        using var response = await _httpClient.GetAsync(url, cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();

        string json = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        var items = JsonSerializer.Deserialize<List<AddressLookupItem>>(json, JsonOptions);
        return items ?? [];
    }

    public Task<ResolvedAddressGroup?> ResolveGroupAsync(
        int streetId,
        int houseId,
        CancellationToken cancellationToken = default) =>
        ResolveGroupAsync(KyivRegionId, DtekKemDsoId, cityId: null, streetId, houseId, cancellationToken);

    public async Task<ResolvedAddressGroup?> ResolveGroupAsync(
        int regionId,
        int dsoId,
        int? cityId,
        int streetId,
        int houseId,
        CancellationToken cancellationToken = default)
    {
        string cityParam = cityId is > 0 ? $"&cityId={cityId.Value}" : string.Empty;
        string url = $"{BaseApiUrl}/addresses/v2/group?regionId={regionId}{cityParam}&streetId={streetId}&houseId={houseId}&dsoId={dsoId}";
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

        client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) ElectroWidget/3.0");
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
