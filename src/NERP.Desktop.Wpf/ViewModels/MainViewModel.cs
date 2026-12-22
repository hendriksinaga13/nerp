using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using NERP.Desktop.Wpf.Services;

namespace NERP.Desktop.Wpf.ViewModels;

public sealed class MainViewModel(NerpApiClient apiClient) : INotifyPropertyChanged
{
    private string _apiBaseUrl = "http://localhost:5080";
    private string _tenantCode = string.Empty;
    private string _username = string.Empty;
    private string _statusMessage = "Sign in with your Tenant Code, Username, and Password.";
    private string _activeUserSummary = "Not signed in";
    private OrgOptionDto? _selectedLegalEntity;
    private OrgOptionDto? _selectedBranch;

    public event PropertyChangedEventHandler? PropertyChanged;

    public ObservableCollection<OrgOptionDto> LegalEntities { get; } = [];
    public ObservableCollection<OrgOptionDto> Branches { get; } = [];

    public string ApiBaseUrl
    {
        get => _apiBaseUrl;
        set { if (_apiBaseUrl != value) { _apiBaseUrl = value; OnPropertyChanged(); } }
    }

    public string TenantCode
    {
        get => _tenantCode;
        set { if (_tenantCode != value) { _tenantCode = value; OnPropertyChanged(); } }
    }

    public string Username
    {
        get => _username;
        set { if (_username != value) { _username = value; OnPropertyChanged(); } }
    }

    public string StatusMessage
    {
        get => _statusMessage;
        private set { if (_statusMessage != value) { _statusMessage = value; OnPropertyChanged(); } }
    }

    public string ActiveUserSummary
    {
        get => _activeUserSummary;
        private set { if (_activeUserSummary != value) { _activeUserSummary = value; OnPropertyChanged(); } }
    }

    public OrgOptionDto? SelectedLegalEntity
    {
        get => _selectedLegalEntity;
        set { if (_selectedLegalEntity != value) { _selectedLegalEntity = value; OnPropertyChanged(); } }
    }

    public OrgOptionDto? SelectedBranch
    {
        get => _selectedBranch;
        set { if (_selectedBranch != value) { _selectedBranch = value; OnPropertyChanged(); } }
    }

    public async Task CheckHealthAsync(CancellationToken cancellationToken)
    {
        StatusMessage = "Checking NERP.Api health...";
        try
        {
            var payload = await apiClient.GetHealthAsync(ApiBaseUrl, cancellationToken);
            StatusMessage = $"Connected: {payload}";
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or UriFormatException)
        {
            StatusMessage = $"Connection failed: {ex.Message}";
        }
    }

    public async Task LoginAsync(string password, CancellationToken cancellationToken)
    {
        StatusMessage = "Authenticating...";
        try
        {
            var auth = await apiClient.LoginAsync(ApiBaseUrl, TenantCode, Username, password, cancellationToken);
            ActiveUserSummary = $"{Username} | Tenant: {TenantCode.ToUpperInvariant()} | Permissions: {auth.Permissions.Count}"
                + (auth.MustChangePassword ? " | [MUST CHANGE PASSWORD]" : string.Empty);

            LegalEntities.Clear();
            foreach (var le in await apiClient.GetLegalEntitiesAsync(ApiBaseUrl, cancellationToken))
            {
                LegalEntities.Add(le);
            }

            SelectedLegalEntity = LegalEntities.FirstOrDefault();
            await LoadBranchesAsync(cancellationToken);
            StatusMessage = "Signed in securely (tokens protected with Windows DPAPI).";
        }
        catch (Exception ex) when (ex is HttpRequestException or InvalidOperationException or TaskCanceledException)
        {
            StatusMessage = $"Sign-in failed: {ex.Message}";
        }
    }

    public async Task LoadBranchesAsync(CancellationToken cancellationToken)
    {
        Branches.Clear();
        var items = await apiClient.GetBranchesAsync(ApiBaseUrl, SelectedLegalEntity?.Id, cancellationToken);
        foreach (var branch in items)
        {
            Branches.Add(branch);
        }

        SelectedBranch = Branches.FirstOrDefault();
    }

    public void Logout()
    {
        apiClient.Logout();
        LegalEntities.Clear();
        Branches.Clear();
        SelectedLegalEntity = null;
        SelectedBranch = null;
        ActiveUserSummary = "Not signed in";
        StatusMessage = "Signed out and cleared DPAPI token store.";
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
