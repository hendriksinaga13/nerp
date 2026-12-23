using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using NERP.Domain.Shared;
using NERP.Modules.Identity.Domain;

namespace NERP.Modules.Identity.Application;

public interface IPasswordHasher
{
    string HashPassword(string password);
    bool VerifyPassword(string password, string storedHash);
}

/// <summary>
/// Salted PBKDF2-HMAC-SHA512 (210,000 iterations, NIST SP 800-63B compliant) with constant-time comparison.
/// Pluggable to Argon2id via IPasswordHasher when native Argon2 NuGet package is enabled.
/// </summary>
public sealed class Pbkdf2PasswordHasher : IPasswordHasher
{
    private const int SaltBytes = 16;
    private const int KeyBytes = 32;
    private const int Iterations = 210_000;

    public string HashPassword(string password)
    {
        if (string.IsNullOrEmpty(password))
        {
            throw new ArgumentException("Password cannot be empty.", nameof(password));
        }

        var salt = RandomNumberGenerator.GetBytes(SaltBytes);
        var hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA512, KeyBytes);
        return $"pbkdf2-sha512${Iterations}${Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}";
    }

    public bool VerifyPassword(string password, string storedHash)
    {
        if (string.IsNullOrEmpty(password) || string.IsNullOrWhiteSpace(storedHash))
        {
            return false;
        }

        var parts = storedHash.Split('$');
        if (parts.Length != 4 || parts[0] != "pbkdf2-sha512" || !int.TryParse(parts[1], out var iterations))
        {
            return false;
        }

        try
        {
            var salt = Convert.FromBase64String(parts[2]);
            var expected = Convert.FromBase64String(parts[3]);
            var actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA512, expected.Length);
            return CryptographicOperations.FixedTimeEquals(actual, expected);
        }
        catch (FormatException)
        {
            return false;
        }
    }
}

public sealed record JwtOptions(string Issuer, string Audience, string SigningSecret, int AccessTokenMinutes = 15, int RefreshTokenDays = 14);

public sealed record JwtTokenPayload(
    Guid TenantId,
    Guid UserId,
    string Username,
    Guid DeviceId,
    bool MustChangePassword,
    IReadOnlyList<string> Permissions,
    long ExpiresAtUnix);

public interface IJwtTokenService
{
    string IssueAccessToken(AuthenticatedPrincipal principal, out DateTimeOffset expiresAtUtc);
    JwtTokenPayload? ValidateAccessToken(string token);
    string GenerateOpaqueRefreshToken();
    string HashToken(string rawToken);
}

public sealed class HmacJwtTokenService(JwtOptions options, IClock clock) : IJwtTokenService
{
    private readonly byte[] _keyBytes = Encoding.UTF8.GetBytes(options.SigningSecret);

    public string IssueAccessToken(AuthenticatedPrincipal principal, out DateTimeOffset expiresAtUtc)
    {
        var now = clock.UtcNow;
        expiresAtUtc = now.AddMinutes(options.AccessTokenMinutes);

        var header = Base64UrlEncode(JsonSerializer.SerializeToUtf8Bytes(new { alg = "HS256", typ = "JWT" }));
        var payloadObj = new
        {
            iss = options.Issuer,
            aud = options.Audience,
            sub = principal.UserId.ToString(),
            tid = principal.TenantId.ToString(),
            usr = principal.Username,
            did = principal.DeviceId.ToString(),
            mcp = principal.MustChangePassword,
            perm = principal.Permissions.OrderBy(p => p, StringComparer.Ordinal).ToArray(),
            iat = now.ToUnixTimeSeconds(),
            exp = expiresAtUtc.ToUnixTimeSeconds(),
            jti = Guid.NewGuid().ToString("N")
        };

        var payload = Base64UrlEncode(JsonSerializer.SerializeToUtf8Bytes(payloadObj));
        var signingInput = $"{header}.{payload}";
        var sig = ComputeHmac(signingInput);
        return $"{signingInput}.{sig}";
    }

    public JwtTokenPayload? ValidateAccessToken(string token)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return null;
        }

        var parts = token.Split('.');
        if (parts.Length != 3)
        {
            return null;
        }

        var expectedSig = ComputeHmac($"{parts[0]}.{parts[1]}");
        var actualBytes = Encoding.ASCII.GetBytes(parts[2]);
        var expectedBytes = Encoding.ASCII.GetBytes(expectedSig);
        if (actualBytes.Length != expectedBytes.Length || !CryptographicOperations.FixedTimeEquals(actualBytes, expectedBytes))
        {
            return null;
        }

        try
        {
            var json = Base64UrlDecode(parts[1]);
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            if (!string.Equals(root.GetProperty("iss").GetString(), options.Issuer, StringComparison.Ordinal)
                || !string.Equals(root.GetProperty("aud").GetString(), options.Audience, StringComparison.Ordinal))
            {
                return null;
            }

            var exp = root.GetProperty("exp").GetInt64();
            if (exp <= clock.UtcNow.ToUnixTimeSeconds())
            {
                return null;
            }

            var perms = root.GetProperty("perm").EnumerateArray()
                .Select(e => e.GetString() ?? string.Empty)
                .Where(s => !string.IsNullOrEmpty(s))
                .ToArray();

            return new JwtTokenPayload(
                Guid.Parse(root.GetProperty("tid").GetString()!),
                Guid.Parse(root.GetProperty("sub").GetString()!),
                root.GetProperty("usr").GetString()!,
                Guid.Parse(root.GetProperty("did").GetString()!),
                root.GetProperty("mcp").GetBoolean(),
                perms,
                exp);
        }
        catch (Exception ex) when (ex is FormatException or JsonException or KeyNotFoundException or InvalidOperationException)
        {
            return null;
        }
    }

    public string GenerateOpaqueRefreshToken() => Base64UrlEncode(RandomNumberGenerator.GetBytes(48));

    public string HashToken(string rawToken)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(rawToken));
        return Convert.ToHexString(hash);
    }

    private string ComputeHmac(string data)
    {
        using var hmac = new HMACSHA256(_keyBytes);
        return Base64UrlEncode(hmac.ComputeHash(Encoding.UTF8.GetBytes(data)));
    }

    private static string Base64UrlEncode(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static byte[] Base64UrlDecode(string input)
    {
        var padded = input.Replace('-', '+').Replace('_', '/');
        padded = (padded.Length % 4) switch
        {
            2 => padded + "==",
            3 => padded + "=",
            _ => padded
        };
        return Convert.FromBase64String(padded);
    }
}

public static class ScopedAuthorizationEvaluator
{
    /// <summary>
    /// Deny-by-default RBAC + hierarchical scope evaluator (Tenant -> LegalEntity -> Branch -> Warehouse).
    /// A null scope field in an assignment grants wildcard access at that level within the tenant.
    /// </summary>
    public static bool IsAuthorized(
        AuthenticatedPrincipal principal,
        string requiredPermission,
        Guid targetTenantId,
        Guid? targetLegalEntityId = null,
        Guid? targetBranchId = null,
        Guid? targetWarehouseId = null)
    {
        if (principal.TenantId == Guid.Empty || principal.TenantId != targetTenantId)
        {
            return false;
        }

        if (!principal.Permissions.Contains(requiredPermission))
        {
            return false;
        }

        if (principal.Scopes.Count == 0)
        {
            return false;
        }

        return principal.Scopes.Any(s =>
            s.TenantId == targetTenantId
            && (!targetLegalEntityId.HasValue || !s.LegalEntityId.HasValue || s.LegalEntityId == targetLegalEntityId)
            && (!targetBranchId.HasValue || !s.BranchId.HasValue || s.BranchId == targetBranchId)
            && (!targetWarehouseId.HasValue || !s.WarehouseId.HasValue || s.WarehouseId == targetWarehouseId));
    }
}
