using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace NERP.Desktop.Wpf.Services;

public sealed record StoredSessionTokens(
    string AccessToken,
    string RefreshToken,
    Guid TenantId,
    Guid UserId,
    Guid DeviceId,
    string Username);

/// <summary>
/// Encrypts session tokens at rest using Windows DPAPI (CurrentUser scope). Never stores plaintext tokens.
/// </summary>
public sealed class DpapiTokenStore
{
    private readonly string _tokenFilePath;

    public DpapiTokenStore()
    {
        var appDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "NERP.Enterprise.V3");
        Directory.CreateDirectory(appDir);
        _tokenFilePath = Path.Combine(appDir, "session.dpapi");
    }

    public void Save(StoredSessionTokens tokens)
    {
        var json = JsonSerializer.Serialize(tokens);
        var plaintext = Encoding.UTF8.GetBytes(json);
        var encrypted = ProtectedData.Protect(plaintext, optionalEntropy: null, scope: DataProtectionScope.CurrentUser);
        File.WriteAllBytes(_tokenFilePath, encrypted);
    }

    public StoredSessionTokens? Load()
    {
        if (!File.Exists(_tokenFilePath))
        {
            return null;
        }

        try
        {
            var encrypted = File.ReadAllBytes(_tokenFilePath);
            var plaintext = ProtectedData.Unprotect(encrypted, optionalEntropy: null, scope: DataProtectionScope.CurrentUser);
            return JsonSerializer.Deserialize<StoredSessionTokens>(Encoding.UTF8.GetString(plaintext));
        }
        catch (Exception ex) when (ex is CryptographicException or JsonException or IOException)
        {
            return null;
        }
    }

    public void Clear()
    {
        if (File.Exists(_tokenFilePath))
        {
            File.Delete(_tokenFilePath);
        }
    }
}
