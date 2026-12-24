using System.Text.Json;

namespace NERP.Desktop.Core.Services;

public sealed record DesktopClientConfig(
    string DefaultServerUrl,
    string LastTenantCode = "",
    string InstallMode = "Client");

public interface IClientConfigStore
{
    string? LastError { get; }
    DesktopClientConfig Load();
    void Save(DesktopClientConfig config);
}

/// <summary>
/// Loads zero-code installer-provisioned client-config.json (AppContext.BaseDirectory)
/// and persists user overrides under %LOCALAPPDATA%\NERP.Enterprise.V3\client-config.json.
/// </summary>
public sealed class FileClientConfigStore : IClientConfigStore
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web) { WriteIndented = true };
    private readonly string _userConfigPath;
    private readonly string _installConfigPath;

    public FileClientConfigStore(string? userConfigPath = null, string? installConfigPath = null)
    {
        var appDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "NERP.Enterprise.V3");
        _userConfigPath = userConfigPath ?? Path.Combine(appDir, "client-config.json");
        _installConfigPath = installConfigPath ?? Path.Combine(AppContext.BaseDirectory, "client-config.json");
    }

    public string? LastError { get; private set; }

    public DesktopClientConfig Load()
    {
        LastError = null;
        var errors = new List<string>();
        foreach (var candidate in new[] { _userConfigPath, _installConfigPath })
        {
            if (!File.Exists(candidate)) continue;
            try
            {
                var cfg = JsonSerializer.Deserialize<DesktopClientConfig>(File.ReadAllText(candidate), JsonOptions);
                if (cfg is not null && !string.IsNullOrWhiteSpace(cfg.DefaultServerUrl))
                {
                    if (errors.Count > 0)
                        LastError = string.Join(" | ", errors);
                    return cfg;
                }

                errors.Add($"Konfigurasi '{Path.GetFileName(candidate)}' tidak memuat DefaultServerUrl yang valid.");
            }
            catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
            {
                errors.Add($"Gagal membaca konfigurasi '{Path.GetFileName(candidate)}': {ex.Message}");
            }
        }

        if (errors.Count > 0)
            LastError = string.Join(" | ", errors);

        return new DesktopClientConfig("http://localhost:8080");
    }

    public void Save(DesktopClientConfig config)
    {
        LastError = null;
        try
        {
            var dir = Path.GetDirectoryName(_userConfigPath);
            if (!string.IsNullOrWhiteSpace(dir))
                Directory.CreateDirectory(dir);
            File.WriteAllText(_userConfigPath, JsonSerializer.Serialize(config, JsonOptions));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LastError = $"Gagal menyimpan konfigurasi '{Path.GetFileName(_userConfigPath)}': {ex.Message}";
        }
    }
}

public sealed class InMemoryClientConfigStore : IClientConfigStore
{
    private DesktopClientConfig _config;

    public InMemoryClientConfigStore(DesktopClientConfig? initial = null)
    {
        _config = initial ?? new DesktopClientConfig("http://localhost:8080");
    }

    public string? LastError => null;
    public DesktopClientConfig Load() => _config;
    public void Save(DesktopClientConfig config) => _config = config;
}
