using NERP.Desktop.Core.Mvvm;
using NERP.Desktop.Core.Services;

namespace NERP.Desktop.Core.ViewModels;

public sealed class LoginViewModel : ViewModelBase
{
    private readonly NerpDesktopApiClient _api;
    private ServerProfile _selectedProfile = DefaultServerProfiles.All[2]; // Localhost Dev default
    private string _serverUrl = DefaultServerProfiles.All[2].BaseUrl;
    private string _tenantCode = string.Empty;
    private string _username = string.Empty;
    private string _password = string.Empty;
    private string _deviceName = Environment.MachineName;
    private string _connectionStatus = "Belum diuji";
    private bool _isConnectionHealthy;
    private string _serverVersion = string.Empty;
    private bool _isServerCompatible;
    private string _validationError = string.Empty;
    private bool _isReLoginModal;

    public LoginViewModel(NerpDesktopApiClient api)
    {
        _api = api;
        TestConnectionCommand = new AsyncRelayCommand(TestConnectionAsync);
        LoginCommand = new AsyncRelayCommand(LoginAsync);
    }

    public event EventHandler<AuthSessionDto>? LoginSucceeded;

    public IReadOnlyList<ServerProfile> ServerProfiles => DefaultServerProfiles.All;

    public ServerProfile SelectedProfile
    {
        get => _selectedProfile;
        set
        {
            if (SetProperty(ref _selectedProfile, value) && !value.IsCustom)
            {
                ServerUrl = value.BaseUrl;
            }
        }
    }

    public string ServerUrl { get => _serverUrl; set => SetProperty(ref _serverUrl, value); }
    public string TenantCode { get => _tenantCode; set => SetProperty(ref _tenantCode, value); }
    public string Username { get => _username; set => SetProperty(ref _username, value); }
    public string Password { get => _password; set => SetProperty(ref _password, value); }
    public string DeviceName { get => _deviceName; set => SetProperty(ref _deviceName, value); }
    public string ConnectionStatus { get => _connectionStatus; private set => SetProperty(ref _connectionStatus, value); }
    public bool IsConnectionHealthy { get => _isConnectionHealthy; private set => SetProperty(ref _isConnectionHealthy, value); }
    public string ServerVersion { get => _serverVersion; private set => SetProperty(ref _serverVersion, value); }
    public bool IsServerCompatible { get => _isServerCompatible; private set => SetProperty(ref _isServerCompatible, value); }
    public string ValidationError { get => _validationError; private set => SetProperty(ref _validationError, value); }
    public bool IsReLoginModal { get => _isReLoginModal; set => SetProperty(ref _isReLoginModal, value); }

    public AsyncRelayCommand TestConnectionCommand { get; }
    public AsyncRelayCommand LoginCommand { get; }

    public async Task<bool> TestConnectionAsync()
    {
        ValidationError = string.Empty;
        if (!Uri.TryCreate(ServerUrl, UriKind.Absolute, out _))
        {
            IsConnectionHealthy = false;
            IsServerCompatible = false;
            ConnectionStatus = "URL server tidak valid.";
            return false;
        }

        _api.BaseUrl = ServerUrl;
        var res = await _api.TestConnectionAsync();
        IsConnectionHealthy = res.IsSuccess;
        if (!res.IsSuccess)
        {
            IsServerCompatible = false;
            ConnectionStatus = $"Gagal terhubung: {res.Problem?.Detail ?? "Unknown error"}";
            return false;
        }

        var info = await _api.CheckServerCompatibilityAsync();
        if (info.IsSuccess && info.Value is not null)
        {
            ServerVersion = info.Value.Version;
            IsServerCompatible = info.Value.Version.StartsWith("3.", StringComparison.Ordinal);
            ConnectionStatus = IsServerCompatible
                ? $"Terhubung (/ready OK) — Server v{ServerVersion} (Kompatibel)"
                : $"Peringatan: Versi server v{ServerVersion} tidak kompatibel dengan Desktop V3.";
            return IsServerCompatible;
        }

        IsServerCompatible = false;
        ConnectionStatus = "Terhubung (/ready OK), tetapi /system/info tidak merespons.";
        return false;
    }

    public async Task<bool> LoginAsync()
    {
        ValidationError = string.Empty;
        if (string.IsNullOrWhiteSpace(TenantCode) || string.IsNullOrWhiteSpace(Username) || string.IsNullOrWhiteSpace(Password))
        {
            ValidationError = "Tenant Code, Username, dan Password wajib diisi.";
            return false;
        }

        _api.BaseUrl = ServerUrl;
        var deviceKey = $"wpf-{Environment.MachineName.ToLowerInvariant()}";
        var res = await _api.LoginAsync(TenantCode.Trim(), Username.Trim(), Password, deviceKey, DeviceName.Trim());
        if (!res.IsSuccess || res.Value is null)
        {
            ValidationError = $"{res.Problem?.Title}: {res.Problem?.Detail} (CorrelationId: {res.Problem?.CorrelationId})";
            return false;
        }

        Password = string.Empty;
        IsReLoginModal = false;
        LoginSucceeded?.Invoke(this, res.Value);
        return true;
    }
}
