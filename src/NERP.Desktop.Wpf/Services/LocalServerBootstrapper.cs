using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;

namespace NERP.Desktop.Wpf.Services;

/// <summary>
/// Automatically starts the bundled local NERP.Api.exe in All-in-One installations bound
/// strictly to loopback (127.0.0.1) and cleanly shuts down the spawned server on exit
/// (BUG-P1-37 — zero LAN exposure, zero orphan API processes).
/// </summary>
public static class LocalServerBootstrapper
{
    private static readonly object ProcessLock = new();
    private static Process? _spawnedProcess;

    public static async Task EnsureLocalServerRunningAsync(string serverUrl, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(serverUrl)) return;
        if (!Uri.TryCreate(serverUrl.Trim(), UriKind.Absolute, out var uri)) return;

        var isLocal = uri.IsLoopback
                      || string.Equals(uri.Host, "localhost", StringComparison.OrdinalIgnoreCase)
                      || string.Equals(uri.Host, "127.0.0.1", StringComparison.Ordinal);
        if (!isLocal) return;

        var apiExe = Path.Combine(AppContext.BaseDirectory, "server", "NERP.Api.exe");
        if (!File.Exists(apiExe)) return;

        if (await IsReadyAsync(uri, ct)) return;

        EnsureLocalSecretsFile();

        var port = uri.IsDefaultPort ? 8080 : uri.Port;
        var psi = new ProcessStartInfo
        {
            FileName = apiExe,
            Arguments = $"--urls http://127.0.0.1:{port}",
            WorkingDirectory = Path.GetDirectoryName(apiExe)!,
            UseShellExecute = false,
            CreateNoWindow = true,
            WindowStyle = ProcessWindowStyle.Hidden
        };

        try
        {
            var proc = Process.Start(psi);
            lock (ProcessLock)
            {
                _spawnedProcess = proc;
            }
        }
        catch
        {
            return;
        }

        // Wait up to 15 seconds for local API /ready endpoint
        for (var i = 0; i < 30; i++)
        {
            await Task.Delay(500, ct);
            if (await IsReadyAsync(uri, ct)) return;
        }
    }

    public static void ShutdownLocalServer()
    {
        Process? proc;
        lock (ProcessLock)
        {
            proc = _spawnedProcess;
            _spawnedProcess = null;
        }

        if (proc is null) return;

        try
        {
            if (!proc.HasExited)
            {
                proc.Kill(entireProcessTree: true);
                proc.WaitForExit(3000);
            }
        }
        catch
        {
            // Best-effort cleanup during application exit
        }
        finally
        {
            proc.Dispose();
        }
    }

    private static async Task<bool> IsReadyAsync(Uri baseUri, CancellationToken ct)
    {
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(2) };
            var readyUri = new Uri(baseUri, "/ready");
            using var resp = await http.GetAsync(readyUri, ct);
            return resp.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }

    private static void EnsureLocalSecretsFile()
    {
        var dir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "NERP.Enterprise.V3");
        Directory.CreateDirectory(dir);

        var secretsPath = Path.Combine(dir, "server-secrets.json");
        if (File.Exists(secretsPath)) return;

        var jwtSecret = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
        var payload = new
        {
            Nerp = new
            {
                Security = new
                {
                    JwtSecret = jwtSecret
                }
            }
        };
        File.WriteAllText(secretsPath, JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }));
    }
}
