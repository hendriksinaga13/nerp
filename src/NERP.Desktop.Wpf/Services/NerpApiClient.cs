using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace NERP.Desktop.Wpf.Services;

public sealed record DesktopAuthResult(
    string AccessToken,
    DateTimeOffset AccessTokenExpiresAtUtc,
    string RefreshToken,
    Guid TenantId,
    Guid UserId,
    Guid DeviceId,
    bool MustChangePassword,
    IReadOnlyList<string> Permissions);

public sealed record OrgOptionDto(Guid Id, string Code, string Name);

/// <summary>
/// Typed HTTP API client for NERP.Desktop.Wpf with automatic refresh-token retry on 401.
/// Desktop never connects directly to PostgreSQL.
/// </summary>
public sealed class NerpApiClient(HttpClient httpClient, DpapiTokenStore tokenStore)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<string> GetHealthAsync(string baseUrl, CancellationToken cancellationToken = default)
    {
        var uri = BuildUri(baseUrl, "/health");
        using var request = new HttpRequestMessage(HttpMethod.Get, uri);
        request.Headers.Add("X-Correlation-Id", Guid.NewGuid().ToString("N"));
        using var response = await httpClient.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStringAsync(cancellationToken);
    }

    public async Task<DesktopAuthResult> LoginAsync(
        string baseUrl,
        string tenantCode,
        string username,
        string password,
        CancellationToken cancellationToken = default)
    {
        var uri = BuildUri(baseUrl, "/api/v1/auth/login");
        var payload = new
        {
            tenantCode,
            username,
            password,
            deviceKey = $"{Environment.MachineName}-{Environment.UserName}",
            deviceName = $"{Environment.MachineName} (WPF)"
        };

        using var response = await httpClient.PostAsJsonAsync(uri, payload, JsonOptions, cancellationToken);
        response.EnsureSuccessStatusCode();
        var auth = await response.Content.ReadFromJsonAsync<DesktopAuthResult>(JsonOptions, cancellationToken)
            ?? throw new InvalidOperationException("Empty authentication response.");

        tokenStore.Save(new StoredSessionTokens(auth.AccessToken, auth.RefreshToken, auth.TenantId, auth.UserId, auth.DeviceId, username));
        return auth;
    }

    public async Task<IReadOnlyList<OrgOptionDto>> GetLegalEntitiesAsync(string baseUrl, CancellationToken cancellationToken = default) =>
        await SendAuthenticatedGetAsync<IReadOnlyList<OrgOptionDto>>(baseUrl, "/api/v1/platform/legal-entities", cancellationToken) ?? [];

    public async Task<IReadOnlyList<OrgOptionDto>> GetBranchesAsync(string baseUrl, Guid? legalEntityId, CancellationToken cancellationToken = default)
    {
        var path = legalEntityId.HasValue
            ? $"/api/v1/platform/branches?legalEntityId={legalEntityId.Value}"
            : "/api/v1/platform/branches";
        return await SendAuthenticatedGetAsync<IReadOnlyList<OrgOptionDto>>(baseUrl, path, cancellationToken) ?? [];
    }

    public void Logout() => tokenStore.Clear();

    private async Task<T?> SendAuthenticatedGetAsync<T>(string baseUrl, string path, CancellationToken cancellationToken)
    {
        var session = tokenStore.Load() ?? throw new InvalidOperationException("Not authenticated.");
        var response = await SendWithBearerAsync(baseUrl, path, session.AccessToken, cancellationToken);

        if (response.StatusCode == HttpStatusCode.Unauthorized)
        {
            response.Dispose();
            var refreshed = await TryRefreshAsync(baseUrl, session, cancellationToken);
            if (refreshed is null)
            {
                tokenStore.Clear();
                throw new InvalidOperationException("Session expired or revoked. Please sign in again.");
            }

            response = await SendWithBearerAsync(baseUrl, path, refreshed.AccessToken, cancellationToken);
        }

        using (response)
        {
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadFromJsonAsync<T>(JsonOptions, cancellationToken);
        }
    }

    private async Task<HttpResponseMessage> SendWithBearerAsync(string baseUrl, string path, string accessToken, CancellationToken ct)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, BuildUri(baseUrl, path));
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        req.Headers.Add("X-Correlation-Id", Guid.NewGuid().ToString("N"));
        return await httpClient.SendAsync(req, ct);
    }

    private async Task<DesktopAuthResult?> TryRefreshAsync(string baseUrl, StoredSessionTokens session, CancellationToken ct)
    {
        using var resp = await httpClient.PostAsJsonAsync(
            BuildUri(baseUrl, "/api/v1/auth/refresh"),
            new { refreshToken = session.RefreshToken },
            JsonOptions,
            ct);

        if (!resp.IsSuccessStatusCode)
        {
            return null;
        }

        var refreshed = await resp.Content.ReadFromJsonAsync<DesktopAuthResult>(JsonOptions, ct);
        if (refreshed is not null)
        {
            tokenStore.Save(new StoredSessionTokens(
                refreshed.AccessToken,
                refreshed.RefreshToken,
                refreshed.TenantId,
                refreshed.UserId,
                refreshed.DeviceId,
                session.Username));
        }

        return refreshed;
    }

    private static Uri BuildUri(string baseUrl, string path) =>
        new($"{baseUrl.Trim().TrimEnd('/')}{path}", UriKind.Absolute);
}
