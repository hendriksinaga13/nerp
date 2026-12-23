namespace NERP.Desktop.Core.Services;

public sealed record StoredSessionTokens(
    string AccessToken,
    string RefreshToken,
    Guid TenantId,
    Guid UserId,
    Guid DeviceId,
    string Username);

public interface ITokenStore
{
    void Save(StoredSessionTokens tokens);
    StoredSessionTokens? Load();
    void Clear();
}

public sealed class InMemoryTokenStore : ITokenStore
{
    private StoredSessionTokens? _tokens;

    public void Save(StoredSessionTokens tokens) => _tokens = tokens;
    public StoredSessionTokens? Load() => _tokens;
    public void Clear() => _tokens = null;
}

public sealed record ServerProfile(string Name, string BaseUrl, bool IsCustom = false);

public static class DefaultServerProfiles
{
    public static IReadOnlyList<ServerProfile> All { get; } =
    [
        new("Production", "https://api.nerp.local"),
        new("Staging / UAT", "https://staging-api.nerp.local"),
        new("Localhost Dev", "http://localhost:5000"),
        new("Custom URL", "http://localhost:5000", IsCustom: true)
    ];
}
