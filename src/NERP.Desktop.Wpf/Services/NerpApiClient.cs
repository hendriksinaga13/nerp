using System.Net.Http;

namespace NERP.Desktop.Wpf.Services;

/// <summary>
/// Typed HTTP API client for NERP.Desktop.Wpf. Desktop never connects directly to PostgreSQL.
/// </summary>
public sealed class NerpApiClient(HttpClient httpClient)
{
    public async Task<string> GetHealthAsync(string baseUrl, CancellationToken cancellationToken = default)
    {
        var trimmed = baseUrl.Trim().TrimEnd('/');
        var uri = new Uri($"{trimmed}/health", UriKind.Absolute);
        using var request = new HttpRequestMessage(HttpMethod.Get, uri);
        request.Headers.Add("X-Correlation-Id", Guid.NewGuid().ToString("N"));
        using var response = await httpClient.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStringAsync(cancellationToken);
    }
}
