using NERP.Desktop.Core.Mvvm;
using NERP.Desktop.Core.Services;

namespace NERP.Desktop.Core.ViewModels;

public sealed class FirstRunSetupViewModel : ViewModelBase
{
    private readonly NerpDesktopApiClient _api;
    private readonly IClientConfigStore _configStore;

    private bool _isOpen;
    private string _companyCode = "PT01";
    private string _companyName = string.Empty;
    private string _adminUsername = "admin";
    private string _adminEmail = string.Empty;
    private string _adminPassword = string.Empty;
    private string _confirmPassword = string.Empty;
    private string _statusMessage = string.Empty;

    public FirstRunSetupViewModel(NerpDesktopApiClient api, IClientConfigStore configStore)
    {
        _api = api;
        _configStore = configStore;
        CompleteSetupCommand = new AsyncRelayCommand(() => CompleteSetupAsync());
    }

    public event EventHandler<(string CompanyCode, string AdminUsername)>? SetupCompleted;

    public bool IsOpen { get => _isOpen; set => SetProperty(ref _isOpen, value); }
    public string CompanyCode { get => _companyCode; set => SetProperty(ref _companyCode, value); }
    public string CompanyName { get => _companyName; set => SetProperty(ref _companyName, value); }
    public string AdminUsername { get => _adminUsername; set => SetProperty(ref _adminUsername, value); }
    public string AdminEmail { get => _adminEmail; set => SetProperty(ref _adminEmail, value); }
    public string AdminPassword { get => _adminPassword; set => SetProperty(ref _adminPassword, value); }
    public string ConfirmPassword { get => _confirmPassword; set => SetProperty(ref _confirmPassword, value); }
    public string StatusMessage { get => _statusMessage; private set => SetProperty(ref _statusMessage, value); }

    public AsyncRelayCommand CompleteSetupCommand { get; }

    public async Task<bool> CheckIfSetupRequiredAsync()
    {
        var res = await _api.GetSetupStatusAsync();
        if (!res.IsSuccess) return false;
        IsOpen = !res.Value;
        return IsOpen;
    }

    public async Task<bool> CompleteSetupAsync()
    {
        StatusMessage = string.Empty;
        if (string.IsNullOrWhiteSpace(CompanyCode) || string.IsNullOrWhiteSpace(CompanyName)
            || string.IsNullOrWhiteSpace(AdminUsername) || string.IsNullOrWhiteSpace(AdminEmail))
        {
            StatusMessage = "Semua kolom perusahaan dan admin wajib diisi.";
            return false;
        }

        if (string.IsNullOrWhiteSpace(AdminPassword) || AdminPassword.Length < 8)
        {
            StatusMessage = "Password admin minimal 8 karakter.";
            return false;
        }

        if (AdminPassword != ConfirmPassword)
        {
            StatusMessage = "Konfirmasi password tidak cocok.";
            return false;
        }

        var res = await _api.CompleteFirstRunSetupAsync(
            CompanyCode.Trim().ToUpperInvariant(),
            CompanyName.Trim(),
            AdminUsername.Trim(),
            AdminEmail.Trim(),
            AdminPassword);

        if (!res.IsSuccess)
        {
            StatusMessage = $"Setup gagal ({res.Problem?.StatusCode}): {res.Problem?.Detail}";
            return false;
        }

        var normalizedCode = CompanyCode.Trim().ToUpperInvariant();
        var cfg = _configStore.Load();
        _configStore.Save(cfg with { LastTenantCode = normalizedCode });

        AdminPassword = string.Empty;
        ConfirmPassword = string.Empty;
        IsOpen = false;
        StatusMessage = "Perusahaan & Admin berhasil dibuat! Silakan masuk.";
        SetupCompleted?.Invoke(this, (normalizedCode, AdminUsername.Trim()));
        return true;
    }
}
